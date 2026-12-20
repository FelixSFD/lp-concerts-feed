namespace LPCalendar.DataStructure.Setlists;

/// <summary>A catalog selection or empty position submitted in a setlist guess.</summary>
public record SetlistGuessSelectionBo(SetlistGuessEntryType Type, uint? Id);

/// <summary>A song, variant, mashup, or empty position in a saved setlist guess.</summary>
public record SetlistGuessEntryBo(SetlistGuessEntryType Type, uint? Id, string? Title, string? AlbumTitle);

/// <summary>The catalog type referenced by a guessed entry.</summary>
public enum SetlistGuessEntryType
{
    /// <summary>A song.</summary>
    Song = 1,

    /// <summary>A song variant.</summary>
    Variant = 2,

    /// <summary>A song mashup.</summary>
    Mashup = 3,

    /// <summary>An unspecified song in this position.</summary>
    Empty = 4
}
