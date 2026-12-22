using Database.Setlists.DataObjects;

namespace Database.Setlists.Repositories;

/// <summary>Persists complete snapshots of setlist game results.</summary>
public interface ISetlistGameResultRepository
{
	/// <summary>Loads the saved result, or null when none has been saved.</summary>
	Task<SetlistGameResultDo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken);
	
	/// <summary>
	/// Loads all saved results for a concert, or an empty stream when none have been saved.
	/// </summary>
	/// <param name="concertId">ID of the concert</param>
	/// <param name="cancellationToken">Token to cancel the operation</param>
	/// <returns>A stream of saved results for the specified concert</returns>
	IAsyncEnumerable<SetlistGameResultDo> GetConcertResultsAsync(string concertId, CancellationToken cancellationToken);

	/// <summary>Atomically saves a result if the supplied prediction still matches the stored guess.</summary>
	Task ReplaceAsync(SetlistGameResultDo result, IReadOnlyList<SetlistGuessEntryDo> prediction, CancellationToken cancellationToken);
}