using dotAPNS;

namespace Service.PushNotifications.Notifications;

/// <summary>Alert that a concert will start soon.</summary>
public sealed class ConcertReminderNotification : BasePushNotification
{
    /// <summary>Identifier of the concert.</summary>
    public required string ConcertId { get; init; }

    /// <summary>Name of the concert's city.</summary>
    public required string CityName { get; init; }

    /// <inheritdoc />
    internal override string TypeName => nameof(ConcertReminderNotification);

    internal override ApplePush GetApnsMessagePayload() => new ApplePush(ApplePushType.Alert)
        .AddAlert($"Linkin Park in {CityName}", "The concert is starting soon! 🔥")
        .AddCollapseId($"{ConcertId}#ConcertReminder")
        .AddCustomProperty("thread-id", ConcertId, true)
        .AddCustomProperty("concertId", ConcertId)
        .AddMutableContent()
        .AddCategory("concertReminder");
}

