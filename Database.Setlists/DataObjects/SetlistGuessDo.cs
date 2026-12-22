using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Setlists.DataObjects;

/// <summary>A user's ordered prediction for a concert.</summary>
[Table("SetlistGuess")]
[PrimaryKey(nameof(ConcertId), nameof(UserId))]
public class SetlistGuessDo : ITimestampedDataObject
{
    /// <summary>Concert being predicted.</summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>Authenticated owner's identifier.</summary>
    [MaxLength(DataConstants.UserIdLength)]
    public required string UserId { get; set; }

    /// <summary>Time the guess was first submitted.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Time the guess was last replaced.</summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Predicted entries in position order.</summary>
    public ICollection<SetlistGuessEntryDo> Entries { get; set; } = [];
}
