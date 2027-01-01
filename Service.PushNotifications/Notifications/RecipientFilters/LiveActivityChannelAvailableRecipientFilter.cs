using Database.Users.DataObjects;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications.Notifications.RecipientFilters;

internal sealed class LiveActivityChannelAvailableRecipientFilter(ILogger<LiveActivityChannelAvailableRecipientFilter> logger)
    : PushNotificationRecipientFilter<LiveActivityChannelAvailableNotification>(logger)
{
    protected override Task<bool> CanReceiveAsync(LiveActivityChannelAvailableNotification notification, DeviceTokenDo device,
        CancellationToken cancellationToken) => Task.FromResult(true);
}
