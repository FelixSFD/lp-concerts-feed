using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Database.Users.DataObjects;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications.Notifications.RecipientFilters;

internal sealed class StageTimeConfirmedRecipientFilter(IUserConcertBookmarkRepository bookmarks, ILogger<StageTimeConfirmedRecipientFilter> logger)
    : PushNotificationRecipientFilter<StageTimeConfirmedNotification>(logger)
{
    protected override async Task<bool> CanReceiveAsync(StageTimeConfirmedNotification notification, DeviceTokenDo device,
        CancellationToken cancellationToken)
    {
        if (!device.ReceiveMainStageTimeUpdates || device.MainStageTimeUpdatesStatus == NotificationBookmarkStatuses.Empty)
            return false;

        var bookmark = await bookmarks.GetByUserIdAndConcertIdAsync(device.UserId!, notification.ConcertId, cancellationToken);
        var status = bookmark?.Status switch
        {
            null or UserConcertBookmarkDo.BookmarkStatus.None => NotificationBookmarkStatuses.None,
            UserConcertBookmarkDo.BookmarkStatus.Bookmarked => NotificationBookmarkStatuses.Bookmarked,
            UserConcertBookmarkDo.BookmarkStatus.Attending => NotificationBookmarkStatuses.Attending,
            _ => NotificationBookmarkStatuses.Empty
        };
        return (device.MainStageTimeUpdatesStatus & status) != 0;
    }
}
