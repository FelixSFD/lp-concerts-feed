using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.DataObjects;

/// <summary>Durable lifecycle and delivery state for a concert broadcast channel.</summary>
[Table("ConcertLiveBroadcast")]
[Index(nameof(NextAttemptAt), nameof(LeaseExpiresAt))]
public sealed class ConcertLiveBroadcastDo
{
    /// <summary>Unique identifier for this concert start.</summary>
    [Key, MaxLength(36)] public required string Id { get; set; }
    /// <summary>Concert that transitioned to the running state.</summary>
    [MaxLength(DataConstants.ConcertIdLength)] public required string ConcertId { get; set; }
    /// <summary>Time at which the transition was persisted.</summary>
    public DateTimeOffset CreatedAt { get; set; }
    /// <summary>Channel allocated by APNs, retained for cleanup even when replaced.</summary>
    public string? ChannelId { get; set; }
    /// <summary>Time at which the channel announcement was accepted by APNs for every eligible device.</summary>
    public DateTimeOffset? AnnouncedAt { get; set; }
    /// <summary>Last live-status revision accepted by APNs.</summary>
    public long LastDeliveredRevision { get; set; }
    /// <summary>Latest APNs timestamp attempted for this channel.</summary>
    public long? LastAttemptTimestamp { get; set; }
    /// <summary>Earliest time at which a failed operation may be retried.</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }
    /// <summary>Number of consecutive delivery failures.</summary>
    public int FailedAttempts { get; set; }
    /// <summary>Worker currently processing this channel.</summary>
    [MaxLength(36)] public string? LeaseOwner { get; set; }
    /// <summary>Expiry of the current worker lease.</summary>
    public DateTimeOffset? LeaseExpiresAt { get; set; }
    /// <summary>Time at which the channel was deleted after its final event.</summary>
    public DateTimeOffset? ClosedAt { get; set; }
}
