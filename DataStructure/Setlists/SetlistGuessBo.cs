namespace LPCalendar.DataStructure.Setlists;

/// <summary>A user's ordered setlist guess for a concert.</summary>
public class SetlistGuessBo
{
    /// <summary>Concert being predicted.</summary>
    public required string ConcertId { get; set; }

    /// <summary>Identifier of the guess owner.</summary>
    public required string UserId { get; set; }

    /// <summary>Time the guess was first submitted.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Time the guess was last replaced.</summary>
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>Predicted entries in performance order.</summary>
    public List<SetlistGuessEntryBo> Entries { get; set; } = [];
}
