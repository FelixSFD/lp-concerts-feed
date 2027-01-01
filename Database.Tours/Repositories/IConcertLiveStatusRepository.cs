using Database.Tours.DataObjects;

namespace Database.Tours.Repositories;

/// <summary>Persists live statuses and their durable change events.</summary>
public interface IConcertLiveStatusRepository
{
    /// <summary>Returns the current snapshot, or null if no status has been reported.</summary>
    Task<ConcertLiveStatusDo?> FindAsync(string concertId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a snapshot and its event atomically. Revision must be zero for a new status or
    /// equal to the last observed revision when updating an existing status.
    /// </summary>
    /// <returns>The persisted snapshot with its new revision.</returns>
    Task<ConcertLiveStatusDo> SaveAsync(ConcertLiveStatusDo status, CancellationToken cancellationToken = default);
}
