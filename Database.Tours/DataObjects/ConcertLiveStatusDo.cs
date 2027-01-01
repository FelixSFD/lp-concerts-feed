using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;

namespace Database.Tours.DataObjects;

/// <summary>Lifecycle of the manually maintained concert live status.</summary>
public enum ConcertLivePhase
{
    /// <summary>The performance has not yet started.</summary>
    Planned,
    /// <summary>The performance is in progress.</summary>
    Running,
    /// <summary>The performance is temporarily paused.</summary>
    Paused,
    /// <summary>The performance has ended.</summary>
    Finished,
    /// <summary>The performance was cancelled.</summary>
    Cancelled
}

/// <summary>The latest explicitly reported status of a concert, independent of its scheduled status.</summary>
[Table("ConcertLiveStatus")]
public class ConcertLiveStatusDo
{
    /// <summary>The concert whose live status this represents.</summary>
    [Key, MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>The current song title, or null when no song is known to be playing.</summary>
    [MaxLength(DataConstants.TitleFieldLength)]
    public string? CurrentSongTitle { get; set; }

    /// <summary>The number of songs played or currently playing, if known.</summary>
    public uint? CurrentSongCount { get; set; }

    /// <summary>The expected number of songs, if known. This is only an estimate.</summary>
    public uint? ExpectedSongCount { get; set; }

    /// <summary>The reported phase of the performance.</summary>
    public ConcertLivePhase Status { get; set; }

    /// <summary>APNs broadcast channel identifier, assigned by the server when available.</summary>
    public string? BroadcastChannelId { get; set; }

    /// <summary>Monotonically increasing revision, also used for optimistic concurrency.</summary>
    [ConcurrencyCheck]
    public long Revision { get; set; }

    /// <summary>UTC time at which this revision was recorded.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
