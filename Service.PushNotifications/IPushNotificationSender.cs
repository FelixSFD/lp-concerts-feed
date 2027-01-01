using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

/// <summary>
/// Interface for sending push notifications to registered endpoints.
/// Implementations of this interface should handle the logic for sending notifications to the appropriate devices based on the registered endpoints and user preferences.
/// </summary>
public interface IPushNotificationSender
{
    /// <summary>
    /// Sends a push notification to the specified user or all users if no user ID is provided.
    /// </summary>
    /// <param name="notification">Notification to send</param>
    /// <param name="userId">ID of the user to send the notification to, or null to send to all users</param>
    /// <param name="cancellationToken">Token to monitor for cancellation requests</param>
    /// <returns>A task that represents the asynchronous operation</returns>
    public Task SendNotificationAsync(BasePushNotification notification, string? userId = null, CancellationToken cancellationToken = default);

    /// <summary>Sends a notification to all registered devices and reports whether every eligible APNs send succeeded.</summary>
    Task<bool> SendNotificationToAllAsync(BasePushNotification notification, CancellationToken cancellationToken = default);
}