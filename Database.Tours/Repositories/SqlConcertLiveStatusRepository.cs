using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Repositories;

/// <summary>SQL persistence for concert live status snapshots and change events.</summary>
public sealed class SqlConcertLiveStatusRepository(ToursDbContext dbContext, TimeProvider timeProvider)
    : IConcertLiveStatusRepository
{
    /// <inheritdoc />
    public Task<ConcertLiveStatusDo?> FindAsync(string concertId, CancellationToken cancellationToken = default) =>
        dbContext.ConcertLiveStatuses.AsNoTracking().SingleOrDefaultAsync(s => s.ConcertId == concertId, cancellationToken);

    /// <inheritdoc />
    public async Task<ConcertLiveStatusDo> SaveAsync(ConcertLiveStatusDo status, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(status);
        var existing = await dbContext.ConcertLiveStatuses.SingleOrDefaultAsync(s => s.ConcertId == status.ConcertId, cancellationToken);
        if ((existing?.Revision ?? 0) != status.Revision)
            throw new DbUpdateConcurrencyException("The concert live status has changed.");

        var nextRevision = checked(status.Revision + 1);
        var now = timeProvider.GetUtcNow();
        if (existing is null)
        {
            existing = new ConcertLiveStatusDo { ConcertId = status.ConcertId };
            dbContext.ConcertLiveStatuses.Add(existing);
        }

        existing.CurrentSongTitle = status.CurrentSongTitle;
        existing.CurrentSongCount = status.CurrentSongCount;
        existing.ExpectedSongCount = status.ExpectedSongCount;
        existing.Status = status.Status;
        existing.Revision = nextRevision;
        existing.UpdatedAt = now;
        var change = new ConcertLiveStatusEventDo
        {
            ConcertId = existing.ConcertId,
            Revision = nextRevision,
            CurrentSongTitle = existing.CurrentSongTitle,
            CurrentSongCount = existing.CurrentSongCount,
            ExpectedSongCount = existing.ExpectedSongCount,
            Status = existing.Status,
            CreatedAt = now
        };
        dbContext.ConcertLiveStatusEvents.Add(change);

        // EF Core commits both changes in one transaction. The concurrency token and
        // unique event index prevent two writers from publishing the same revision.
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Do not accidentally retry this failed write when the scoped context is reused.
            dbContext.Entry(existing).State = EntityState.Detached;
            dbContext.Entry(change).State = EntityState.Detached;
            throw;
        }
        return existing;
    }
}

