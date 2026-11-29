using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Amazon.DynamoDBv2.DataModel;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Common.Contracts.Generated.Models;
using LPCalendar.DataStructure.Entities;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Service.PushNotifications;
using Xunit;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace Service.PushNotifications.Tests;

public class PushEndpointServiceTests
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

    private static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["PushNotifications:PlatformApplicationArn"] = "application",
        ["PushNotifications:NotificationRegistrationsTableName"] = "registrations"
    }).Build();
}


