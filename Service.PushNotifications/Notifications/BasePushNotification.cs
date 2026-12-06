using dotAPNS;

namespace Service.PushNotifications.Notifications;

public abstract class BasePushNotification
{
    /// <summary>
    /// The name of the notification type, used for logging and filtering purposes.
    /// </summary>
    internal abstract string TypeName { get; }
    
    /// <summary>
    /// Gets the APNS message payload for the notification.
    /// </summary>
    /// <returns>The APNS message payload.</returns>
    internal abstract ApplePush GetApnsMessagePayload();
}