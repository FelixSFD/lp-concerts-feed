using System;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Common.Contracts.Generated.Models;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Database.Users.Repositories;
using LPCalendar.DataStructure.Setlists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Server.Api.Auth;
using Server.Api.Controllers;
using Server.Api.Controllers.SetlistGame;
using Service.Setlists;
using Service.Users;
using Xunit;

namespace DataStructure.Tests;

public class SetlistGuessApiTests
{
    [Fact]
    public void RoutesRequireOwnerAuthenticationAndManagerRole()
    {
        var type = typeof(SetlistGuessesController);
        Assert.Equal("v3/concerts/{concertId}", type.GetCustomAttribute<RouteAttribute>()!.Template);
        foreach (var name in new[]
                 {
                     nameof(SetlistGuessesController.GetMySetlistGuess),
                     nameof(SetlistGuessesController.PutMySetlistGuess),
                     nameof(SetlistGuessesController.DeleteMySetlistGuess)
                 })
            Assert.NotNull(type.GetMethod(name)!.GetCustomAttribute<AuthorizeAttribute>());
        foreach (var name in new[]
                 {
                     nameof(SetlistGuessesController.PutEvaluationSetlist),
                     nameof(SetlistGuessesController.DeleteEvaluationSetlist)
                 })
            Assert.Contains(RoleNames.ManageSetlists,
                type.GetMethod(name)!.GetCustomAttribute<AuthorizeRolesAttribute>()!.Roles);
        Assert.True(type.GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);
    }

    [Fact]
    public async Task SavedResult_IsPrivate_AdminOnlyRecalculation_AndMissingIsNotFound()
    {
        var type = typeof(SetlistGameResultsController);
        Assert.NotNull(type.GetMethod(nameof(SetlistGameResultsController.GetMyResultAsync))!
            .GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal(RoleNames.Admin, type.GetMethod(nameof(SetlistGameResultsController.RecalculateResultAsync))!
            .GetCustomAttribute<AuthorizeRolesAttribute>()!.Roles);
        Assert.True(type.GetCustomAttribute<ResponseCacheAttribute>()!.NoStore);

        var results = Substitute.For<ISetlistGameResultRepository>();
        var concertRepository = Substitute.For<IConcertRepository>();
        var schedulerFactory = Substitute.For<Quartz.ISchedulerFactory>();
        var outputCacheStore = Substitute.For<IOutputCacheStore>();
        var userService = new UserService(Substitute.For<IUserRepository>(), Substitute.For<IAlbumRepository>(), Substitute.For<IUserDirectory>(), NullLogger<UserService>.Instance);
        var controller = new SetlistGameResultsController(new SetlistGameResultService(results, concertRepository, outputCacheStore, null!), userService, schedulerFactory, NullLogger<SetlistGameResultsController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "owner")], "test"))
                }
            }
        };
        Assert.IsType<NotFoundResult>((await controller.GetMyResultAsync("concert", default)).Result);
        await results.Received(1).GetAsync("concert", "owner", default);
        controller.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<UnauthorizedResult>((await controller.GetMyResultAsync("concert", default)).Result);
    }

    [Theory]
    [InlineData(SetlistGuessItemTypeDto.Song, SetlistGuessEntryType.Song)]
    [InlineData(SetlistGuessItemTypeDto.Variant, SetlistGuessEntryType.Variant)]
    [InlineData(SetlistGuessItemTypeDto.Mashup, SetlistGuessEntryType.Mashup)]
    [InlineData(SetlistGuessItemTypeDto.Empty, SetlistGuessEntryType.Empty)]
    public void GuessTypes_MapInBothDirections(SetlistGuessItemTypeDto dto, SetlistGuessEntryType bo)
    {
        Assert.Equal(bo, Server.Api.DtoMapper.ToBo(dto));
        Assert.Equal(dto, Server.Api.DtoMapper.ToDto(bo));
    }

    [Fact]
    public void GuessTypes_RejectUnknownValues()
    {
        Assert.Throws<ArgumentException>(() => Server.Api.DtoMapper.ToBo((SetlistGuessItemTypeDto)0));
        Assert.Throws<InvalidOperationException>(() => Server.Api.DtoMapper.ToDto((SetlistGuessEntryType)0));
    }

    [Fact]
    public async Task PutUsesAuthenticatedIdentityRatherThanBody()
    {
        var repository = Substitute.For<ISetlistGuessRepository>();
        var concertRepository = Substitute.For<IConcertRepository>();
        concertRepository.GetByPrimaryKeyAsync("concert", Arg.Any<CancellationToken>())
            .Returns(new ConcertDo
            {
                Id = "concert",
                PostedStartTime = DateTime.UtcNow.AddDays(1),
                Venue = new VenueDo { CountryCode = "US", CurrentName = "Venue", TimeZone = "UTC" }
            });
        repository.CatalogItemsExistAsync(
            Arg.Any<System.Collections.Generic.IReadOnlyCollection<SetlistGuessEntryDo>>(),
            Arg.Any<CancellationToken>()).Returns(true);
        repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((new SetlistGuessDo { ConcertId = "concert", UserId = "owner", CreatedAt = DateTimeOffset.UtcNow },
                true));
        var controller = new SetlistGuessesController(
            new SetlistGuessService(repository, Substitute.For<ISetlistRepository>(), concertRepository, null!,
                NullLogger<SetlistGuessService>.Instance))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "owner")],
                        "test"))
                }
            }
        };
        var result = await controller.PutMySetlistGuess("concert", new SetlistGuessRequestDto
        {
            Entries = [new SetlistGuessItemDto { Type = SetlistGuessItemTypeDto.Song, Id = 1 }]
        }, default);
        Assert.IsType<CreatedAtActionResult>(result.Result);
        await repository.Received(1).ReplaceAsync("concert", "owner",
            Arg.Any<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(), default);

        controller.HttpContext.User = new ClaimsPrincipal();
        Assert.IsType<UnauthorizedResult>((await controller.GetMySetlistGuess("concert", default)).Result);
    }

    [Fact]
    public void GuessRequest_IgnoresUnknownFields()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter<SetlistGuessItemTypeDto>(
            JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        var request = JsonSerializer.Deserialize<SetlistGuessRequestDto>(
            "{\"userId\":\"other\",\"entries\":[{\"type\":\"song\",\"id\":1,\"act\":1,\"extraNotes\":\"note\"}]}",
            options);
        var entry = Assert.Single(request!.Entries);
        Assert.Equal(SetlistGuessItemTypeDto.Song, entry.Type);
        Assert.Equal(1, entry.Id);
    }
}