using Database.Users.DataObjects;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications.Notifications.RecipientFilters;

internal sealed class ConcertSyncSilentRecipientFilter(ILogger<ConcertSyncSilentRecipientFilter> logger)
    : PushNotificationRecipientFilter<ConcertSyncSilentPushNotification>(logger)
{
    protected override Task<bool> CanReceiveAsync(ConcertSyncSilentPushNotification notification, DeviceTokenDo device,
        CancellationToken cancellationToken)
    {
        // Any device can receive this notification, so we always return true.
        return Task.FromResult(true);
    }
}
