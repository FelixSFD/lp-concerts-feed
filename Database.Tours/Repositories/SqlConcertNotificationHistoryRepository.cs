using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Repositories;

/// <summary>SQL implementation of concert notification history.</summary>
public sealed class SqlConcertNotificationHistoryRepository(ToursDbContext dbContext) : IConcertNotificationHistoryRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ConcertDo>> FindDueRemindersAsync(DateTimeOffset now, string? concertId = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = now.UtcDateTime;
        var latestStart = utcNow.AddHours(1);
        var query = dbContext.Concerts.AsNoTracking()
            .Include(c => c.Venue).ThenInclude(v => v.City)
            .Where(c => c.DeletedAt == null && c.Status != ConcertDo.ConcertStatus.Cancelled &&
                        c.Status != ConcertDo.ConcertStatus.Past &&
                        (c.MainStageTime ?? c.PostedStartTime) > utcNow &&
                        (c.MainStageTime ?? c.PostedStartTime) <= latestStart &&
                        !dbContext.ConcertNotificationHistory.Any(h => h.ConcertId == c.Id));

        if (concertId != null)
            query = query.Where(c => c.Id == concertId);

        return await query.OrderBy(c => c.MainStageTime ?? c.PostedStartTime).ThenBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddAsync(ConcertNotificationHistoryDo entry, CancellationToken cancellationToken = default)
    {
        dbContext.ConcertNotificationHistory.Add(entry);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // A later broadcast in the same scope must not retry this failed entry implicitly.
            dbContext.Entry(entry).State = EntityState.Detached;
            throw;
        }
    }
}

