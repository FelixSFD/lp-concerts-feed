using dotAPNS;

namespace Service.PushNotifications.Notifications;

/// <summary>
/// A silent push notification used to trigger a concert sync operation on the client side.
/// This notification does not display any alert or sound to the user, but instead prompts the application to perform a background sync of concert data.
/// </summary>
public class ConcertSyncSilentPushNotification : BasePushNotification
{
    internal override string TypeName => nameof(ConcertSyncSilentPushNotification);
    
    internal override ApplePush GetApnsMessagePayload()
    {
        return new ApplePush(ApplePushType.Background)
            .AddContentAvailable()
            .AddCategory("concertSyncSilentPush")
            .AddCollapseId("concert_sync_silent_push")
            .AddCustomProperty("thread-id", "concert_sync", true);
    }
}