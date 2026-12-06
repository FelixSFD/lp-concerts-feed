using Database.Tours.DataObjects;

namespace Database.Tours.Repositories;

/// <summary>Provides concert notification history and reminder candidates.</summary>
public interface IConcertNotificationHistoryRepository
{
    /// <summary>Finds concerts starting within one hour which have no notification history.</summary>
    /// <param name="now">Current UTC instant.</param>
    /// <param name="concertId">When specified, restricts the result to this concert.</param>
    /// <param name="cancellationToken">Token used to cancel the query.</param>
    Task<IReadOnlyList<ConcertDo>> FindDueRemindersAsync(DateTimeOffset now, string? concertId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Persists a completed notification broadcast.</summary>
    Task AddAsync(ConcertNotificationHistoryDo entry, CancellationToken cancellationToken = default);
}
