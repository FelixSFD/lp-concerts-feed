using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Repositories;

/// <summary>SQL persistence for ActivityKit registrations.</summary>
public sealed class SqlConcertLiveActivityRegistrationRepository(ToursDbContext dbContext)
    : IConcertLiveActivityRegistrationRepository
{
    /// <inheritdoc />
    public Task<ConcertLiveActivityRegistrationDo?> FindAsync(string id, CancellationToken cancellationToken = default) =>
        dbContext.ConcertLiveActivityRegistrations.SingleOrDefaultAsync(r => r.Id == id, cancellationToken);

    /// <inheritdoc />
    public void Add(ConcertLiveActivityRegistrationDo registration) => dbContext.ConcertLiveActivityRegistrations.Add(registration);

    /// <inheritdoc />
    public void Remove(ConcertLiveActivityRegistrationDo registration) => dbContext.ConcertLiveActivityRegistrations.Remove(registration);

    /// <inheritdoc />
    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.SaveChangesAsync(cancellationToken);
}
