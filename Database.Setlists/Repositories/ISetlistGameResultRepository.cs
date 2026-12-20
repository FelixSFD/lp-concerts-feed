using Database.Setlists.DataObjects;

namespace Database.Setlists.Repositories;

/// <summary>Persists complete snapshots of setlist game results.</summary>
public interface ISetlistGameResultRepository
{
	/// <summary>Loads the saved result, or null when none has been saved.</summary>
	Task<SetlistGameResultDo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken);

	/// <summary>Atomically saves a result if the supplied prediction still matches the stored guess.</summary>
	Task ReplaceAsync(SetlistGameResultDo result, IReadOnlyList<SetlistGuessEntryDo> prediction, CancellationToken cancellationToken);
}