namespace LPCalendar.DataStructure.Setlists;

/// <summary>A song, variant, or mashup in a setlist guess.</summary>
public record SetlistGuessEntryBo(SetlistGuessEntryType Type, uint Id);

/// <summary>The catalog type referenced by a guessed entry.</summary>
public enum SetlistGuessEntryType
{
    /// <summary>A song.</summary>
    Song = 1,

    /// <summary>A song variant.</summary>
    Variant = 2,

    /// <summary>A song mashup.</summary>
    Mashup = 3
}
