using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

/// <summary>
/// Queues push notifications for best-effort delivery in the background.
/// Notifications may be lost on shutdown or when the queue is full.
/// </summary>
public interface IPushNotificationQueue
{
    /// <summary>
    /// Attempts to enqueue a notification without waiting for delivery or available capacity.
    /// </summary>
    /// <param name="notification">The notification to deliver. Do not modify it after enqueueing.</param>
    /// <param name="userId">Optional recipient; otherwise the notification is broadcast.</param>
    /// <returns>Whether the notification was accepted.</returns>
    bool TryEnqueue(BasePushNotification notification, string? userId = null);
}
