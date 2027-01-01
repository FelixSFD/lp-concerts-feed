using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Tests.Repositories;

public class SqlConcertLiveStatusRepositoryTests : ToursDbIntegrationTestsBase
{
    [Fact]
    public async Task Migration_CreatesLiveStatusTables()
    {
        await DbContext.Database.EnsureDeletedAsync();
        await DbContext.Database.MigrateAsync();
        Assert.Empty(await DbContext.ConcertLiveStatuses.ToListAsync());
        Assert.Empty(await DbContext.ConcertLiveStatusEvents.ToListAsync());
        Assert.Empty(await DbContext.ConcertLiveActivityRegistrations.ToListAsync());
    }

    [Fact]
    public async Task Save_PersistsRevisionAndImmutableEvents_RejectsStaleRevision()
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo { CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin" };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo { Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow });
        await DbContext.SaveChangesAsync();

        var repository = new SqlConcertLiveStatusRepository(DbContext, TimeProvider.System);
        var first = await repository.SaveAsync(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, CurrentSongTitle = "First", CurrentSongCount = 1
        });
        Assert.Equal(1, first.Revision);
        DbContext.ChangeTracker.Clear();

        var second = await repository.SaveAsync(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Revision = 1, Status = ConcertLivePhase.Running, CurrentSongTitle = "Second", CurrentSongCount = 2
        });
        Assert.Equal(2, second.Revision);
        DbContext.ChangeTracker.Clear();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => repository.SaveAsync(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Revision = 1, Status = ConcertLivePhase.Finished
        }));

        var current = await repository.FindAsync("concert");
        Assert.Equal("Second", current!.CurrentSongTitle);
        var events = await DbContext.ConcertLiveStatusEvents.OrderBy(e => e.Revision).ToListAsync();
        Assert.Equal(new long[] { 1, 2 }, events.Select(e => e.Revision));
        Assert.Equal(new[] { "First", "Second" }, events.Select(e => e.CurrentSongTitle));
    }

    [Fact]
    public async Task Save_MissingConcert_DoesNotPersistStatusOrEvent()
    {
        var repository = new SqlConcertLiveStatusRepository(DbContext, TimeProvider.System);
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveAsync(new ConcertLiveStatusDo
        {
            ConcertId = "missing", Status = ConcertLivePhase.Planned
        }));
        // The repository must detach both failed writes so this scoped context is reusable.
        await DbContext.SaveChangesAsync();
        Assert.Empty(await DbContext.ConcertLiveStatuses.ToListAsync());
        Assert.Empty(await DbContext.ConcertLiveStatusEvents.ToListAsync());
    }
}


