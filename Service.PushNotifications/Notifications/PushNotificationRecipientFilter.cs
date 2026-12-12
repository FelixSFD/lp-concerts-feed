using Common.Utils.Diagnostics;
using Database.Users.DataObjects;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications.Notifications;

// Add and register one filter per notification type. Anonymous devices bypass filters in the sender.
internal interface IPushNotificationRecipientFilter
{
    Type NotificationType { get; }
    Task<bool> CanReceiveAsync(BasePushNotification notification, DeviceTokenDo device, CancellationToken cancellationToken);
}

internal abstract class PushNotificationRecipientFilter<TNotification>(ILogger<PushNotificationRecipientFilter<TNotification>> logger) : IPushNotificationRecipientFilter
    where TNotification : BasePushNotification
{
    public Type NotificationType => typeof(TNotification);

    /// <summary>
    /// Determines whether the specified device can receive the given notification.
    /// This method is called for each device that is a potential recipient of the notification.
    /// </summary>
    /// <param name="notification">The notification to be sent.</param>
    /// <param name="device">The device that may receive the notification.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a boolean indicating whether the device can receive the notification.</returns>
    public async Task<bool> CanReceiveAsync(BasePushNotification notification, DeviceTokenDo device, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("notificationType", notification.TypeName);
        activity?.AddTag("deviceTokenId", device.Id);
        
        Log.ApplyDeviceTokenFilterStart(logger, GetType().Name, device.Id);
        
        var result = await CanReceiveAsync((TNotification)notification, device, cancellationToken);
        Log.ApplyDeviceTokenFilterResult(logger, GetType().Name, device.Id, result);
        return result;
    }

    protected abstract Task<bool> CanReceiveAsync(TNotification notification, DeviceTokenDo device, CancellationToken cancellationToken);
}
