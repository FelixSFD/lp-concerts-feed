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
    /// The confirmed main stage time for the concert.
    /// </summary>
    public required DateTime MainStageTime { get; set; }
    
    /// <summary>
    /// The time zone of the concert
    /// </summary>
    public required TimeZoneInfo TimeZone { get; set; }
    
    internal override string GetApnsMessagePayload()
    {
        // Implement the payload generation logic here
        return "{}";
    }
}