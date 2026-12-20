using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Common.Contracts.Generated.Models;
using Database.Setlists;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Server.Api.Auth;
using Server.Api.Controllers;
using Server.Api.ExceptionHandling;
using Service.Setlists;
using Xunit;

namespace DataStructure.Tests;

public class SetlistGuessHttpTests
{
    [Fact]
    public async Task EndpointsEnforceAuthenticationOwnershipAndManagerPermissions()
    {
        var repository = Substitute.For<ISetlistGuessRepository>();
        var song = new SongDo { Id = 1, Title = "Song", Album = new AlbumDo { Title = "Album" } };
        var variant = new SongVariantDo { Id = 2, Song = song, VariantName = "Acoustic" };
        repository.GetAsync("concert", "owner", Arg.Any<CancellationToken>()).Returns(new SetlistGuessDo
        {
            ConcertId = "concert", UserId = "owner", CreatedAt = DateTimeOffset.UtcNow,
            Entries =
            [
                new SetlistGuessEntryDo { ConcertId = "concert", UserId = "owner", Position = 2, SongMashupId = 3,
                    SongMashup = new SongMashupDo { Id = 3, Title = "Mashup" } },
                new SetlistGuessEntryDo { ConcertId = "concert", UserId = "owner", Position = 0, SongId = 1, Song = song },
                new SetlistGuessEntryDo { ConcertId = "concert", UserId = "owner", Position = 1, SongVariantId = 2, SongVariant = variant },
                new SetlistGuessEntryDo { ConcertId = "concert", UserId = "owner", Position = 3 }
            ]
        });
        repository.CatalogItemsExistAsync(Arg.Any<System.Collections.Generic.IReadOnlyCollection<SetlistGuessEntryDo>>(),
            Arg.Any<CancellationToken>()).Returns(true);
        repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(SetlistGuessDo Guess, bool Created)>(new GuessingClosedException()));
        repository.ReplaceAsync("concert", "owner",
                Arg.Any<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((new SetlistGuessDo
            {
                ConcertId = "concert", UserId = "owner", CreatedAt = DateTimeOffset.UtcNow,
                Entries = [new SetlistGuessEntryDo { ConcertId = "concert", UserId = "owner", Position = 0,
                    SongVariantId = 2, SongVariant = variant }]
            }, true));
        repository.GetEvaluationSetlistAsync("concert", Arg.Any<CancellationToken>()).Returns((uint?)42);
        repository.SetEvaluationSetlistAsync("concert", 1, Arg.Any<CancellationToken>()).Returns(true);
        repository.DeleteEvaluationSetlistAsync("concert", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new EvaluationSetlistInUseException()));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(
                    new JsonStringEnumConverter<SetlistGuessItemTypeDto>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
            })
            .AddApplicationPart(typeof(SetlistGuessesController).Assembly);
        builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddOutputCache();
        builder.Services.AddSingleton(repository);
        builder.Services.AddScoped<SetlistGuessService>();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
        await using var app = builder.Build();
        app.UseExceptionHandler();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        try
        {
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
            using var client = new HttpClient { BaseAddress = new Uri(System.Linq.Enumerable.Single(address)) };
            const string guessPath = "/v3/concerts/concert/setlist-guess/me";
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(guessPath)).StatusCode);
            client.DefaultRequestHeaders.Add("X-Test-User", "owner");
            var owned = await client.GetAsync(guessPath);
            Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
            Assert.True(owned.Headers.CacheControl!.NoStore);
            var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            jsonOptions.Converters.Add(new JsonStringEnumConverter<SetlistGuessItemTypeDto>(
                JsonNamingPolicy.CamelCase, allowIntegerValues: false));
            var response = await owned.Content.ReadFromJsonAsync<SetlistGuessResponseDto>(jsonOptions);
            Assert.NotNull(response);
            Assert.Equal("concert", response.ConcertId);
            Assert.Equal(new[] { SetlistGuessItemTypeDto.Song, SetlistGuessItemTypeDto.Variant,
                SetlistGuessItemTypeDto.Mashup, SetlistGuessItemTypeDto.Empty }, System.Linq.Enumerable.Select(response.Entries, entry => entry.Type));
            Assert.Equal(new long?[] { 1, 2, 3, null }, System.Linq.Enumerable.Select(response.Entries, entry => entry.Id));
            Assert.Equal(new[] { "Song", "Song (Acoustic)", "Mashup", null },
                System.Linq.Enumerable.Select(response.Entries, entry => entry.Title));
            Assert.Equal(new[] { "Album", "Album", null, null },
                System.Linq.Enumerable.Select(response.Entries, entry => entry.AlbumTitle));
            using var raw = JsonDocument.Parse(await owned.Content.ReadAsStringAsync());
            Assert.Equal("song", raw.RootElement.GetProperty("entries")[0].GetProperty("type").GetString());
            Assert.Equal("variant", raw.RootElement.GetProperty("entries")[1].GetProperty("type").GetString());
            Assert.Equal("mashup", raw.RootElement.GetProperty("entries")[2].GetProperty("type").GetString());
            var empty = raw.RootElement.GetProperty("entries")[3];
            Assert.Equal("empty", empty.GetProperty("type").GetString());
            Assert.Equal(JsonValueKind.Null, empty.GetProperty("id").ValueKind);
            Assert.Equal(JsonValueKind.Null, empty.GetProperty("title").ValueKind);
            Assert.Equal(JsonValueKind.Null, empty.GetProperty("albumTitle").ValueKind);
            using var requestContent = new StringContent(
                "{\"userId\":\"other\",\"entries\":[{\"type\":\"song\",\"id\":1,\"act\":1,\"extraNotes\":\"note\"},{\"type\":\"empty\",\"id\":null},{\"type\":\"variant\",\"id\":2,\"title\":\"spoof\",\"albumTitle\":\"spoof\"},{\"type\":\"mashup\",\"id\":3},{\"type\":\"empty\",\"id\":null}]}",
                System.Text.Encoding.UTF8, "application/json");
            var created = await client.PutAsync(guessPath, requestContent);
            Assert.True(created.StatusCode == HttpStatusCode.Created,
                $"Expected Created, got {created.StatusCode}: {await created.Content.ReadAsStringAsync()}");
            await repository.Received(1).ReplaceAsync("concert", "owner",
                Arg.Is<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(entries =>
                    entries.Count == 5 && entries[0].SongId == 1 && entries[0].Position == 0 &&
                    entries[1].SongId == null && entries[1].SongVariantId == null && entries[1].SongMashupId == null && entries[1].Position == 1 &&
                    entries[2].SongVariantId == 2 && entries[2].Position == 2 &&
                    entries[3].SongMashupId == 3 && entries[3].Position == 3 &&
                    entries[4].SongId == null && entries[4].SongVariantId == null && entries[4].SongMashupId == null && entries[4].Position == 4), Arg.Any<CancellationToken>());
            using var allEmptyContent = new StringContent(
                "{\"entries\":[{\"type\":\"empty\",\"id\":null},{\"type\":\"empty\"}]}",
                System.Text.Encoding.UTF8, "application/json");
            Assert.Equal(HttpStatusCode.Created, (await client.PutAsync(guessPath, allEmptyContent)).StatusCode);
            await repository.Received(1).ReplaceAsync("concert", "owner",
                Arg.Is<System.Collections.Generic.IReadOnlyList<SetlistGuessEntryDo>>(entries => entries.Count == 2 &&
                    entries[0].Position == 0 && entries[0].SongId == null && entries[0].SongVariantId == null && entries[0].SongMashupId == null &&
                    entries[1].Position == 1 && entries[1].SongId == null && entries[1].SongVariantId == null && entries[1].SongMashupId == null),
                Arg.Any<CancellationToken>());
            using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
            Assert.Equal("variant", createdJson.RootElement.GetProperty("entries")[0].GetProperty("type").GetString());
            Assert.Equal("Song (Acoustic)", createdJson.RootElement.GetProperty("entries")[0].GetProperty("title").GetString());
            Assert.Equal("Album", createdJson.RootElement.GetProperty("entries")[0].GetProperty("albumTitle").GetString());
            var designated = await client.GetFromJsonAsync<EvaluationSetlistResponseDto>("/v3/concerts/concert/evaluation-setlist");
            Assert.Equal(42, designated!.SetlistId);
            client.DefaultRequestHeaders.Remove("X-Test-User");
            client.DefaultRequestHeaders.Add("X-Test-User", "other");
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(guessPath)).StatusCode);
            var forbidden = await client.PutAsJsonAsync("/v3/concerts/concert/evaluation-setlist", new { setlistId = 1 });
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            var duplicate = await client.PutAsJsonAsync(guessPath, new { entries = new[] { new { type = "song", id = 1 }, new { type = "song", id = 1 } } });
            Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
            foreach (var json in new[]
            {
                "{\"entries\":[{\"type\":1,\"id\":1}]}",
                "{\"entries\":[{\"type\":\"unknown\",\"id\":1}]}",
                "{\"entries\":[{\"type\":\"song\",\"id\":4294967296}]}",
                "{\"entries\":[{\"type\":\"song\",\"id\":-1}]}",
                "{\"entries\":[{\"type\":\"song\",\"id\":0}]}",
                "{\"entries\":[{\"type\":\"song\",\"id\":null}]}",
                "{\"entries\":[{\"type\":\"song\"}]}",
                "{\"entries\":[{\"type\":\"empty\",\"id\":1}]}",
                "{\"entries\":[null]}",
                "{\"entries\":[{\"id\":1}]}",
                "{\"entries\":null}",
                "{\"entries\":[]}",
                "{}"
            })
            {
                using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
                var invalidResponse = await client.PutAsync(guessPath, content);
                Assert.True(invalidResponse.StatusCode == HttpStatusCode.BadRequest,
                    $"Expected BadRequest for {json}, got {invalidResponse.StatusCode}.");
            }
            var closed = await client.PutAsJsonAsync(guessPath, new { entries = new[] { new { type = "song", id = 1 } } });
            Assert.Equal(HttpStatusCode.Conflict, closed.StatusCode);
            client.DefaultRequestHeaders.Add("X-Test-Role", RoleNames.ManageSetlists);
            foreach (var json in new[] { "{}", "{\"setlistId\":4294967296}", "{\"setlistId\":-1}" })
            {
                using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
                Assert.Equal(HttpStatusCode.BadRequest,
                    (await client.PutAsync("/v3/concerts/concert/evaluation-setlist", content)).StatusCode);
            }
            var allowed = await client.PutAsJsonAsync("/v3/concerts/concert/evaluation-setlist", new { setlistId = 1, other = true });
            Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict,
                (await client.DeleteAsync("/v3/concerts/concert/evaluation-setlist")).StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private sealed class TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user))
                return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], Scheme.Name);
            if (Request.Headers.TryGetValue("X-Test-Role", out var role))
                identity.AddClaim(new Claim(ClaimTypes.Role, role.ToString()));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
