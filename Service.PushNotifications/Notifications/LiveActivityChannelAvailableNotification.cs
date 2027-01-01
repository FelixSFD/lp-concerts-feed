using dotAPNS;

namespace Service.PushNotifications.Notifications;

/// <summary>Informs devices that a concert's Live Activity broadcast channel is available.</summary>
public sealed class LiveActivityChannelAvailableNotification : BasePushNotification
{
    /// <summary>Creates a silent announcement for the specified concert and APNs channel.</summary>
    public LiveActivityChannelAvailableNotification(string concertId, string channelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(concertId);
        ArgumentException.ThrowIfNullOrWhiteSpace(channelId);
        ConcertId = concertId;
        ChannelId = channelId;
    }

    /// <summary>The concert whose channel is ready.</summary>
    public string ConcertId { get; }
    /// <summary>The APNs broadcast channel identifier.</summary>
    public string ChannelId { get; }
    internal override string TypeName => nameof(LiveActivityChannelAvailableNotification);

    internal override ApplePush GetApnsMessagePayload() => new ApplePush(ApplePushType.Background)
        .AddContentAvailable()
        .SetPriority(5)
        .AddCategory("concertLiveActivityChannelAvailable")
        // dotAPNS otherwise serializes this APNs-defined numeric field as a string.
        .AddCustomProperty("content-available", 1, true)
        .AddCustomProperty("concertId", ConcertId)
        .AddCustomProperty("broadcastChannelId", ChannelId);
}

