using Database.Setlists.DataObjects;

namespace Database.Setlists.Repositories;

/// <summary>Persists guesses and evaluation setlist designations.</summary>
public interface ISetlistGuessRepository
{
    /// <summary>Returns the owner's guess, if the concert and guess exist.</summary>
    Task<SetlistGuessDo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken);

    /// <summary>Streams all guesses for a concert, or an empty stream if none exist.</summary>
    /// <remarks>The database context must remain alive while the stream is enumerated.</remarks>
    IAsyncEnumerable<SetlistGuessDo> GetByConcertIdAsync(string concertId);

    /// <summary>Returns whether all referenced catalog entries exist.</summary>
    Task<bool> CatalogItemsExistAsync(IReadOnlyCollection<SetlistGuessEntryDo> entries, CancellationToken cancellationToken);

    /// <summary>Atomically creates or replaces a guess while the concert is planned.</summary>
    Task<(SetlistGuessDo Guess, bool Created)> ReplaceAsync(string concertId, string userId,
        IReadOnlyList<SetlistGuessEntryDo> entries, CancellationToken cancellationToken);

    /// <summary>Deletes an existing guess while the concert is planned.</summary>
    Task<bool> DeleteAsync(string concertId, string userId, CancellationToken cancellationToken);

    /// <summary>Returns a concert's designated setlist, if any.</summary>
    Task<uint?> GetEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken);

    /// <summary>Sets the designation if the setlist belongs to the concert.</summary>
    Task<bool> SetEvaluationSetlistAsync(string concertId, uint setlistId, CancellationToken cancellationToken);

    /// <summary>Removes the designation, if it exists.</summary>
    Task<bool> DeleteEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken);
}
