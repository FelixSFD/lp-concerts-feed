using Database.Users.DataObjects;

namespace Service.PushNotifications.Notifications;

// Add and register one filter per notification type. Anonymous devices bypass filters in the sender.
internal interface IPushNotificationRecipientFilter
{
    Type NotificationType { get; }
    Task<bool> CanReceiveAsync(BasePushNotification notification, DeviceTokenDo device, CancellationToken cancellationToken);
}

internal abstract class PushNotificationRecipientFilter<TNotification> : IPushNotificationRecipientFilter
    where TNotification : BasePushNotification
{
    public Type NotificationType => typeof(TNotification);

    public Task<bool> CanReceiveAsync(BasePushNotification notification, DeviceTokenDo device, CancellationToken cancellationToken) =>
        CanReceiveAsync((TNotification)notification, device, cancellationToken);

    protected abstract Task<bool> CanReceiveAsync(TNotification notification, DeviceTokenDo device, CancellationToken cancellationToken);
}
