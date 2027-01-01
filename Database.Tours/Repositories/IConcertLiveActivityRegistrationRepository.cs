using Database.Tours.DataObjects;

namespace Database.Tours.Repositories;

/// <summary>Stores ActivityKit registration records.</summary>
public interface IConcertLiveActivityRegistrationRepository
{
    /// <summary>Loads a tracked registration by its client-generated identifier.</summary>
    Task<ConcertLiveActivityRegistrationDo?> FindAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Adds a registration to the current unit of work.</summary>
    void Add(ConcertLiveActivityRegistrationDo registration);

    /// <summary>Removes a registration from the current unit of work.</summary>
    void Remove(ConcertLiveActivityRegistrationDo registration);

    /// <summary>Commits changes, checking registration versions and token uniqueness.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
