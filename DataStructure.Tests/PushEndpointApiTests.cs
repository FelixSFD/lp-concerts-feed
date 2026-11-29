using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Amazon.DynamoDBv2.DataModel;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Common.Contracts.Generated.Models;
using LPCalendar.DataStructure.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Server.Api.Controllers;
using Server.Api.Services;
using Xunit;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace DataStructure.Tests;

public class PushEndpointApiTests
{
    [Fact]
    public async Task Register_SavesPreferencesAndRemovesOtherUsers()
    {
        var sns = Substitute.For<IAmazonSimpleNotificationService>();
        var db = Substitute.For<IDynamoDBContext>();
        var search = Substitute.For<IAsyncSearch<NotificationUserEndpoint>>();
        var old = new NotificationUserEndpoint { UserId = "old", EndpointArn = "endpoint" };
        var current = new NotificationUserEndpoint { UserId = "user", EndpointArn = "endpoint" };
        sns.CreatePlatformEndpointAsync(Arg.Any<CreatePlatformEndpointRequest>(), Arg.Any<CancellationToken>())
            .Returns(new CreatePlatformEndpointResponse { EndpointArn = "endpoint" });
        db.QueryAsync<NotificationUserEndpoint>("endpoint", Arg.Any<QueryConfig>()).Returns(search);
        search.GetRemainingAsync(Arg.Any<CancellationToken>()).Returns(new List<NotificationUserEndpoint> { old, current });
        var service = new PushEndpointService(sns, db, Config(), TimeProvider.System);
        var request = new RegisterPushEndpointRequestDto
        {
            UserId = "user", DeviceToken = "token", ReceiveConcertReminders = false,
            ConcertRemindersStatus = [ReminderStatus.Attending, ReminderStatus.None, ReminderStatus.Bookmarked],
            MainStageTimeUpdatesStatus = [StageStatus.Bookmarked, StageStatus.None, StageStatus.Attending]
        };
        using var cts = new CancellationTokenSource();

        await service.RegisterAsync(request, cts.Token);

        await sns.Received(1).CreatePlatformEndpointAsync(Arg.Is<CreatePlatformEndpointRequest>(r =>
            r.PlatformApplicationArn == "application" && r.Token == "token"), cts.Token);
        await db.Received(1).SaveAsync(Arg.Is<NotificationUserEndpoint>(e =>
            e.UserId == "user" && e.EndpointArn == "endpoint" && e.LastChange != null &&
            !e.ReceiveConcertReminders && e.ReceiveMainStageTimeUpdates && e.ReceiveSetlistSongPremiereAlerts &&
            e.ConcertRemindersStatusStrings.AsEnumerable().SequenceEqual(new[] { "Attending", "None", "Bookmarked" }) &&
            e.MainStageTimeUpdatesStatusStrings.AsEnumerable().SequenceEqual(new[] { "Bookmarked", "None", "Attending" })),
            Arg.Is<SaveConfig>(c => c.OverrideTableName == "registrations"), cts.Token);
        db.Received(1).QueryAsync<NotificationUserEndpoint>("endpoint", Arg.Is<QueryConfig>(c =>
            c.OverrideTableName == "registrations" && c.IndexName == NotificationUserEndpoint.EndpointArnIndex));
        await db.Received(1).DeleteAsync(old, Arg.Is<DeleteConfig>(c => c.OverrideTableName == "registrations"), cts.Token);
        await db.DidNotReceive().DeleteAsync(current, Arg.Any<DeleteConfig>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_EmptyStatusListsRemainEmpty()
    {
        var sns = Substitute.For<IAmazonSimpleNotificationService>();
        var db = Substitute.For<IDynamoDBContext>();
        var search = Substitute.For<IAsyncSearch<NotificationUserEndpoint>>();
        sns.CreatePlatformEndpointAsync(Arg.Any<CreatePlatformEndpointRequest>(), Arg.Any<CancellationToken>())
            .Returns(new CreatePlatformEndpointResponse { EndpointArn = "endpoint" });
        db.QueryAsync<NotificationUserEndpoint>("endpoint", Arg.Any<QueryConfig>()).Returns(search);
        search.GetRemainingAsync(Arg.Any<CancellationToken>()).Returns(new List<NotificationUserEndpoint>());

        await new PushEndpointService(sns, db, Config(), TimeProvider.System).RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ConcertRemindersStatus = [], MainStageTimeUpdatesStatus = [] }, CancellationToken.None);

        await db.Received(1).SaveAsync(Arg.Is<NotificationUserEndpoint>(e =>
            e.ConcertRemindersStatusStrings.Length == 0 && e.MainStageTimeUpdatesStatusStrings.Length == 0),
            Arg.Any<SaveConfig>(), CancellationToken.None);
    }

    [Fact]
    public async Task Register_AnonymousDeviceUsesDefaultPreferences()
    {
        var sns = Substitute.For<IAmazonSimpleNotificationService>();
        var db = Substitute.For<IDynamoDBContext>();
        var search = Substitute.For<IAsyncSearch<NotificationUserEndpoint>>();
        sns.CreatePlatformEndpointAsync(Arg.Any<CreatePlatformEndpointRequest>(), Arg.Any<CancellationToken>())
            .Returns(new CreatePlatformEndpointResponse { EndpointArn = "endpoint" });
        db.QueryAsync<NotificationUserEndpoint>("endpoint", Arg.Any<QueryConfig>()).Returns(search);
        search.GetRemainingAsync(Arg.Any<CancellationToken>()).Returns(new List<NotificationUserEndpoint>());

        await new PushEndpointService(sns, db, Config(), TimeProvider.System)
            .RegisterAsync(new RegisterPushEndpointRequestDto { DeviceToken = "token" }, CancellationToken.None);

        await db.Received(1).SaveAsync(Arg.Is<NotificationUserEndpoint>(e =>
            e.UserId == NotificationUserEndpoint.NoUser && e.ReceiveConcertReminders && e.ReceiveMainStageTimeUpdates &&
            e.ReceiveSetlistSongPremiereAlerts && e.ConcertRemindersStatusStrings.Length == 3 &&
            e.MainStageTimeUpdatesStatusStrings.Length == 3), Arg.Any<SaveConfig>(), CancellationToken.None);
    }

    [Fact]
    public async Task Register_MissingConfigurationFailsBeforeCallingAws()
    {
        var sns = Substitute.For<IAmazonSimpleNotificationService>();
        var service = new PushEndpointService(sns, Substitute.For<IDynamoDBContext>(),
            new ConfigurationBuilder().Build(), TimeProvider.System);
        await Assert.ThrowsAsync<ConfigurationErrorsException>(() => service.RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token" }, CancellationToken.None));
        await sns.DidNotReceive().CreatePlatformEndpointAsync(Arg.Any<CreatePlatformEndpointRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Controller_UsesV3RouteAndRejectsInvalidInput()
    {
        Assert.Equal("v3/notifications/push", typeof(PushNotificationsController).GetCustomAttribute<RouteAttribute>()!.Template);
        Assert.NotNull(typeof(PushNotificationsController).GetMethod(nameof(PushNotificationsController.RegisterPushEndpoint))!.GetCustomAttribute<HttpPutAttribute>());
        var controller = new PushNotificationsController(null!);
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = " " }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ConcertRemindersStatus = [(ReminderStatus)999] }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", MainStageTimeUpdatesStatus = [(StageStatus)999] }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ReceiveConcertReminders = null }, CancellationToken.None));
    }

    [Fact]
    public void GeneratedDto_DeserializesDefaultsAndEnumStatusItems()
    {
        var request = JsonSerializer.Deserialize<RegisterPushEndpointRequestDto>(
            "{\"deviceToken\":\"token\",\"concertRemindersStatus\":[\"None\",\"Bookmarked\",\"Attending\"],\"mainStageTimeUpdatesStatus\":[\"Attending\"],\"receiveMainStageTimeUpdates\":false}",
            JsonOptions())!;

        Assert.Equal("token", request.DeviceToken);
        Assert.True(request.ReceiveConcertReminders);
        Assert.False(request.ReceiveMainStageTimeUpdates);
        Assert.True(request.ReceiveSetlistSongPremiereAlerts);
        Assert.Equal(new[] { ReminderStatus.None, ReminderStatus.Bookmarked, ReminderStatus.Attending }, request.ConcertRemindersStatus);
        Assert.Equal(new[] { StageStatus.Attending }, request.MainStageTimeUpdatesStatus);
    }

    [Theory]
    [InlineData("concertRemindersStatus", "\"invalid\"")]
    [InlineData("concertRemindersStatus", "null")]
    [InlineData("concertRemindersStatus", "1")]
    [InlineData("mainStageTimeUpdatesStatus", "\"invalid\"")]
    [InlineData("mainStageTimeUpdatesStatus", "null")]
    [InlineData("mainStageTimeUpdatesStatus", "1")]
    public void GeneratedDto_RejectsInvalidEnumItems(string property, string value)
    {
        var json = $"{{\"deviceToken\":\"token\",\"{property}\":[{value}]}}";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RegisterPushEndpointRequestDto>(json, JsonOptions()));
    }

    private static JsonSerializerOptions JsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter<ReminderStatus>(allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<StageStatus>(allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["PushNotifications:PlatformApplicationArn"] = "application",
        ["PushNotifications:NotificationRegistrationsTableName"] = "registrations"
    }).Build();
}

