namespace Service.PushNotifications.Notifications;

public abstract class BasePushNotification
{
    internal abstract string GetApnsMessagePayload();
}