using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Database.Users.DataObjects;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Service.PushNotifications.Notifications;
using Service.PushNotifications.Notifications.RecipientFilters;
using Xunit;

namespace Service.PushNotifications.Tests;

public class ConcertReminderNotificationTests
{
    [Theory]
    [InlineData(null, NotificationBookmarkStatuses.None, true)]
    [InlineData(null, NotificationBookmarkStatuses.Attending, false)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.None, NotificationBookmarkStatuses.None, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked, NotificationBookmarkStatuses.Bookmarked, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, NotificationBookmarkStatuses.Attending, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, NotificationBookmarkStatuses.Bookmarked, false)]
    [InlineData((UserConcertBookmarkDo.BookmarkStatus)99, NotificationBookmarkStatuses.All, false)]
    public async Task Filter_UsesReminderBookmarkPreferences(UserConcertBookmarkDo.BookmarkStatus? status,
        NotificationBookmarkStatuses selected, bool expected)
    {
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        bookmarks.GetByUserIdAndConcertIdAsync("user", "concert", Arg.Any<CancellationToken>())
            .Returns(status is null ? null : new UserConcertBookmarkDo { UserId = "user", ConcertId = "concert", Status = status.Value });
        IPushNotificationRecipientFilter filter = new ConcertReminderRecipientFilter(bookmarks, NullLogger<ConcertReminderRecipientFilter>.Instance);
        var device = new DeviceTokenDo { Token = "token", Platform = DeviceTokenDo.PlatformApple, UserId = "user", ReceiveConcertReminders = true, ConcertRemindersStatus = selected };
        using var cts = new CancellationTokenSource();

        Assert.Equal(expected, await filter.CanReceiveAsync(Notification(), device, cts.Token));
        await bookmarks.Received(1).GetByUserIdAndConcertIdAsync("user", "concert", cts.Token);
    }

    [Theory]
    [InlineData(false, NotificationBookmarkStatuses.All)]
    [InlineData(true, NotificationBookmarkStatuses.Empty)]
    public async Task Filter_DisabledOrEmpty_DoesNotLoadBookmark(bool enabled, NotificationBookmarkStatuses selected)
    {
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        IPushNotificationRecipientFilter filter = new ConcertReminderRecipientFilter(bookmarks, NullLogger<ConcertReminderRecipientFilter>.Instance);
        var device = new DeviceTokenDo { Token = "token", Platform = DeviceTokenDo.PlatformApple, UserId = "user", ReceiveConcertReminders = enabled, ConcertRemindersStatus = selected };

        Assert.False(await filter.CanReceiveAsync(Notification(), device, CancellationToken.None));
        await bookmarks.DidNotReceive().GetByUserIdAndConcertIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Notification_HasCompatiblePayloadAndRegisteredFilter()
    {
        var payload = Notification().GetApnsMessagePayload();
        Assert.Equal("concertReminder", payload.Category);
        Assert.Equal("concert#ConcertReminder", payload.CollapseId);
        Assert.True(payload.IsMutableContent);
        Assert.Equal("concert", payload.CustomProperties["concertId"]);
        Assert.Equal("concert", payload.CustomApsProperties["thread-id"]);
        var services = new ServiceCollection();
        services.AddPushNotificationSender();
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IPushNotificationRecipientFilter) &&
                                               descriptor.ImplementationType == typeof(ConcertReminderRecipientFilter));
    }

    private static ConcertReminderNotification Notification() => new() { ConcertId = "concert", CityName = "Berlin" };
}

