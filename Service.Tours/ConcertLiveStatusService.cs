using Common.Database.DataObjects;
using Database.Tours.Repositories;
using LPCalendar.DataStructure.Tours;
using Service.Tours.Exceptions;

namespace Service.Tours;

/// <summary>Reads and updates explicitly reported concert live status snapshots.</summary>
public sealed class ConcertLiveStatusService(IConcertRepository concerts, IConcertLiveStatusRepository statuses)
{
    /// <summary>Returns the latest live status, or null if none has been reported.</summary>
    public async Task<ConcertLiveStatusBo?> GetAsync(string concertId, CancellationToken cancellationToken = default)
    {
        ValidateConcertId(concertId);
        var concert = await concerts.GetByPrimaryKeyWithoutReferencesAsync(concertId, cancellationToken);
        return concert is null || concert.DeletedAt is not null
            ? null
            : (await statuses.FindAsync(concertId, cancellationToken))?.ToBo();
    }

    /// <summary>
    /// Records a new status revision and a durable change event. The caller supplies its
    /// last observed revision, or zero when creating the first snapshot.
    /// </summary>
    public async Task<ConcertLiveStatusBo> UpdateAsync(UpdateConcertLiveStatusBo status, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(status);
        ValidateConcertId(status.ConcertId);
        if (status.Revision < 0 || !Enum.IsDefined(status.Status))
            throw new ArgumentException("The revision or live status is invalid.", nameof(status));
        if (status.CurrentSongTitle is { } title &&
            (string.IsNullOrWhiteSpace(title) || title.Length > DataConstants.TitleFieldLength))
            throw new ArgumentException("The current song title is invalid.", nameof(status));

        var concert = await concerts.GetByPrimaryKeyWithoutReferencesAsync(status.ConcertId, cancellationToken);
        if (concert is null || concert.DeletedAt is not null)
            throw new ConcertNotFoundException(status.ConcertId);

        // The expected count is an estimate and may be lower than the actual count.
        return (await statuses.SaveAsync(status.ToDo(), cancellationToken)).ToBo();
    }

    private static void ValidateConcertId(string concertId)
    {
        if (string.IsNullOrWhiteSpace(concertId) || concertId.Length > DataConstants.ConcertIdLength)
            throw new ArgumentException("The concert ID is invalid.", nameof(concertId));
    }
}

