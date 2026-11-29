using dotAPNS;

namespace Service.PushNotifications.Notifications;

public abstract class BasePushNotification
{
    internal abstract ApplePush GetApnsMessagePayload();
}