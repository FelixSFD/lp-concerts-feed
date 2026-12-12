using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;

namespace Database.Tours.DataObjects;

/// <summary>A notification broadcast associated with a concert.</summary>
[Table("ConcertNotificationHistory")]
public class ConcertNotificationHistoryDo
{
    /// <summary>Database identifier of the history entry.</summary>
    [Key]
    public long Id { get; set; }

    /// <summary>Identifier of the concert.</summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>Kind of concert notification.</summary>
    public ConcertNotificationEventType EventType { get; set; }

    /// <summary>Time at which the broadcast completed.</summary>
    public DateTimeOffset SentAt { get; set; }

    /// <summary>The concert associated with the notification.</summary>
    [ForeignKey(nameof(ConcertId))]
    public ConcertDo Concert { get; set; } = null!;
}

/// <summary>Types of concert notification events.</summary>
public enum ConcertNotificationEventType
{
    Updated,
    UpdatedSchedule,
    Reminder
}
