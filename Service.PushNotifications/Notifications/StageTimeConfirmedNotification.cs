using dotAPNS;

namespace Service.PushNotifications.Notifications;

/// <summary>
/// Represents a push notification indicating that the stage time has been confirmed.
/// </summary>
public class StageTimeConfirmedNotification : BasePushNotification
{
    /// <summary>
    /// ID of the concert for which the stage time has been confirmed.
    /// </summary>
    public required string ConcertId { get; set; }

    /// <summary>
    /// Name of the city where the concert is taking place.
    /// </summary>
    public required string CityName { get; set; }
    
    /// <summary>
    /// Name of the country where the concert is taking place.
    /// </summary>
    public required string CountryName { get; set; }

    /// <summary>
    /// The confirmed main stage time for the concert.
    /// </summary>
    public required DateTime MainStageTime { get; set; }
    
    /// <summary>
    /// The time zone of the concert
    /// </summary>
    public required TimeZoneInfo TimeZone { get; set; }
    
    /// <inheritdoc/>
    internal override string TypeName => nameof(StageTimeConfirmedNotification);
    
    internal override ApplePush GetApnsMessagePayload()
    {
        return new ApplePush(ApplePushType.Alert)
            .AddAlert($"Linkin Park in {CityName}",
                $"Stage time for Linkin Park confirmed: {MainStageTime:HH:mm} ({TimeZone.Id})")
            .AddCollapseId($"stage_time_confirmed_{ConcertId}")
            .AddCustomProperty("thread-id", ConcertId, true)
            .AddMutableContent()
            .AddCategory("concertStartTimeConfirmed");
    }
}