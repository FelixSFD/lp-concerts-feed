using Common.Contracts.Generated.Models;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using NSubstitute;
using Service.PushNotifications;
using Xunit;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace Service.PushNotifications.Tests;

public class PushEndpointServiceTests
{
    [Fact]
    public async Task Register_SavesPreferencesAndUser()
    {
        var repository = NewRepository();
        var service = new PushEndpointService(repository);
        var request = new RegisterPushEndpointRequestDto
        {
            UserId = "user", DeviceToken = "token", ReceiveConcertReminders = false,
            ConcertRemindersStatus = [ReminderStatus.Attending, ReminderStatus.None],
            MainStageTimeUpdatesStatus = [StageStatus.Bookmarked]
        };
        using var cts = new CancellationTokenSource();

        await service.RegisterAsync(request, cts.Token);

        await repository.Received(1).TryAddAsync(Arg.Is<DeviceTokenDo>(e =>
            e.UserId == "user" && e.Token == "token" && e.Platform == DeviceTokenDo.PlatformApple &&
            !e.ReceiveConcertReminders && e.ReceiveMainStageTimeUpdates && e.ReceiveSetlistSongPremiereAlerts &&
            e.ConcertRemindersStatus == (NotificationBookmarkStatuses.Attending | NotificationBookmarkStatuses.None) &&
            e.MainStageTimeUpdatesStatus == NotificationBookmarkStatuses.Bookmarked), cts.Token);
    }

    [Fact]
    public async Task Register_EmptyStatusListsRemainEmpty()
    {
        var repository = NewRepository();

        await new PushEndpointService(repository).RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ConcertRemindersStatus = [], MainStageTimeUpdatesStatus = [] }, CancellationToken.None);

        await repository.Received(1).TryAddAsync(Arg.Is<DeviceTokenDo>(e =>
            e.ConcertRemindersStatus == NotificationBookmarkStatuses.Empty && e.MainStageTimeUpdatesStatus == NotificationBookmarkStatuses.Empty), CancellationToken.None);
    }

    [Fact]
    public async Task Register_AnonymousDeviceUsesDefaultPreferences()
    {
        var repository = NewRepository();

        await new PushEndpointService(repository)
            .RegisterAsync(new RegisterPushEndpointRequestDto { DeviceToken = "token" }, CancellationToken.None);

        await repository.Received(1).TryAddAsync(Arg.Is<DeviceTokenDo>(e =>
            e.UserId == null && e.ReceiveConcertReminders && e.ReceiveMainStageTimeUpdates &&
            e.ReceiveSetlistSongPremiereAlerts && e.ConcertRemindersStatus == NotificationBookmarkStatuses.All &&
            e.MainStageTimeUpdatesStatus == NotificationBookmarkStatuses.All), CancellationToken.None);
    }

    [Theory]
    [InlineData(ReminderStatus.None, StageStatus.None, NotificationBookmarkStatuses.None)]
    [InlineData(ReminderStatus.Bookmarked, StageStatus.Bookmarked, NotificationBookmarkStatuses.Bookmarked)]
    [InlineData(ReminderStatus.Attending, StageStatus.Attending, NotificationBookmarkStatuses.Attending)]
    public async Task Register_MapsEachStatus(ReminderStatus reminder, StageStatus stage, NotificationBookmarkStatuses expected)
    {
        var repository = NewRepository();
        await new PushEndpointService(repository).RegisterAsync(new RegisterPushEndpointRequestDto
        {
            DeviceToken = "token", ConcertRemindersStatus = [reminder, reminder], MainStageTimeUpdatesStatus = [stage]
        }, CancellationToken.None);
        await repository.Received(1).TryAddAsync(Arg.Is<DeviceTokenDo>(e =>
            e.ConcertRemindersStatus == expected && e.MainStageTimeUpdatesStatus == expected), CancellationToken.None);
    }

    [Fact]
    public async Task Register_InvalidStatusDoesNotSave()
    {
        var repository = NewRepository();
        var service = new PushEndpointService(repository);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ConcertRemindersStatus = [(ReminderStatus)999] }, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", MainStageTimeUpdatesStatus = [(StageStatus)999] }, CancellationToken.None));
        await repository.DidNotReceive().FindByTokenAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await repository.DidNotReceive().TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_UpdatesExistingDeviceAndPreservesIdentityAndUsage()
    {
        var repository = NewRepository();
        var used = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var existing = new DeviceTokenDo { Id = "old-id", Token = "token", Platform = DeviceTokenDo.PlatformApple, UserId = "old", LastUsedAt = used };
        using var cts = new CancellationTokenSource();
        repository.FindByTokenAsync(DeviceTokenDo.PlatformApple, "token", cts.Token).Returns(existing);

        await new PushEndpointService(repository).RegisterAsync(new RegisterPushEndpointRequestDto
        {
            DeviceToken = "token", UserId = null, ReceiveConcertReminders = false,
            ConcertRemindersStatus = [], MainStageTimeUpdatesStatus = [StageStatus.Attending]
        }, cts.Token);

        Assert.Equal("old-id", existing.Id);
        Assert.Equal(used, existing.LastUsedAt);
        Assert.Null(existing.UserId);
        Assert.False(existing.ReceiveConcertReminders);
        Assert.Equal(NotificationBookmarkStatuses.Empty, existing.ConcertRemindersStatus);
        Assert.Equal(NotificationBookmarkStatuses.Attending, existing.MainStageTimeUpdatesStatus);
        repository.Received(1).Update(existing);
        await repository.Received(1).SaveChangesAsync(cts.Token);
        await repository.DidNotReceive().TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_WhenConcurrentInsertWins_ReloadsAndUpdatesDevice()
    {
        var repository = NewRepository();
        var existing = new DeviceTokenDo { Token = "token", Platform = DeviceTokenDo.PlatformApple, UserId = "old" };
        repository.FindByTokenAsync(DeviceTokenDo.PlatformApple, "token", Arg.Any<CancellationToken>())
            .Returns((DeviceTokenDo?)null, existing);
        repository.TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>()).Returns(false);

        await new PushEndpointService(repository).RegisterAsync(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", UserId = "new" }, CancellationToken.None);

        Assert.Equal("new", existing.UserId);
        repository.Received(1).Update(existing);
        await repository.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    private static IDeviceTokenRepository NewRepository()
    {
        var repository = Substitute.For<IDeviceTokenRepository>();
        repository.TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>()).Returns(true);
        return repository;
    }
}


