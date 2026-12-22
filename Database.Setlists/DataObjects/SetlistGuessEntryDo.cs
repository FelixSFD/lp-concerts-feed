using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Setlists.DataObjects;

/// <summary>One song, variant, mashup, or empty position in a predicted setlist.</summary>
[Table("SetlistGuessEntry")]
[PrimaryKey(nameof(ConcertId), nameof(UserId), nameof(Position))]
public class SetlistGuessEntryDo
{
    /// <summary>Concert identifier.</summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>Guess owner's identifier.</summary>
    [MaxLength(DataConstants.UserIdLength)]
    public required string UserId { get; set; }

    /// <summary>Zero-based position in the guess.</summary>
    public uint Position { get; set; }

    /// <summary>Predicted song, when this entry is a song.</summary>
    public uint? SongId { get; set; }

    /// <summary>Predicted variant, when this entry is a variant.</summary>
    public uint? SongVariantId { get; set; }

    /// <summary>Predicted mashup, when this entry is a mashup.</summary>
    public uint? SongMashupId { get; set; }

    /// <summary>Owning guess.</summary>
    public SetlistGuessDo Guess { get; set; } = null!;

    /// <summary>Referenced song, if this entry is a song.</summary>
    public SongDo? Song { get; set; }

    /// <summary>Referenced song variant, if this entry is a variant.</summary>
    public SongVariantDo? SongVariant { get; set; }

    /// <summary>Referenced mashup, if this entry is a mashup.</summary>
    public SongMashupDo? SongMashup { get; set; }
}
