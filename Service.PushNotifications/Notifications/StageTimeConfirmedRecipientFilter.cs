using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Database.Users.DataObjects;

namespace Service.PushNotifications.Notifications;

internal sealed class StageTimeConfirmedRecipientFilter(IUserConcertBookmarkRepository bookmarks)
    : PushNotificationRecipientFilter<StageTimeConfirmedNotification>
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
