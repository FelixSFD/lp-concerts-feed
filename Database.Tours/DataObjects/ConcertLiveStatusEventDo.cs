using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.DataObjects;

/// <summary>A durable snapshot of a live status revision awaiting publication.</summary>
[Table("ConcertLiveStatusEvent")]
[Index(nameof(ConcertId), nameof(Revision), IsUnique = true)]
public class ConcertLiveStatusEventDo
{
    /// <summary>Unique event identifier.</summary>
    [Key]
    public long Id { get; set; }

    /// <summary>Concert associated with the change.</summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>Revision of the snapshot.</summary>
    public long Revision { get; set; }

    /// <summary>Current song title in this revision.</summary>
    [MaxLength(DataConstants.TitleFieldLength)]
    public string? CurrentSongTitle { get; set; }

    /// <summary>Number of songs played or currently playing, if known.</summary>
    public uint? CurrentSongCount { get; set; }

    /// <summary>Estimated total song count, if known.</summary>
    public uint? ExpectedSongCount { get; set; }

    /// <summary>Performance phase in this revision.</summary>
    public ConcertLivePhase Status { get; set; }

    /// <summary>UTC time at which this revision was recorded.</summary>
    public DateTimeOffset CreatedAt { get; set; }
}
