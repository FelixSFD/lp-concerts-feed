using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.Tests.Repositories;

public class SqlConcertNotificationHistoryRepositoryTests : ToursDbIntegrationTestsBase
{
    [Fact]
    public async Task Migration_CreatesHistoryTable()
    {
        await DbContext.Database.EnsureDeletedAsync();
        await DbContext.Database.MigrateAsync();
        Assert.Empty(await DbContext.ConcertNotificationHistory.ToListAsync());
    }

    [Fact]
    public async Task FindDueReminders_UsesEffectiveUtcStartAndExcludesAnyHistory()
    {
        var now = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo { CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin" };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();

        ConcertDo Concert(string id, int postedMinutes, int? stageMinutes = null) => new()
        {
            Id = id, ConcertTypeId = 1, VenueId = venue.Id,
            PostedStartTime = now.UtcDateTime.AddMinutes(postedMinutes),
            MainStageTime = stageMinutes.HasValue ? now.UtcDateTime.AddMinutes(stageMinutes.Value) : null
        };

        var deleted = Concert("deleted", 20); deleted.DeletedAt = now;
        var cancelled = Concert("cancelled", 20); cancelled.Status = ConcertDo.ConcertStatus.Cancelled;
        var pastStatus = Concert("past-status", 20); pastStatus.Status = ConcertDo.ConcertStatus.Past;
        DbContext.Concerts.AddRange(Concert("boundary", 60), Concert("stage-due", -120, 30),
            Concert("stage-late", 20, 61), Concert("past", -1), Concert("starting-now", 0),
            Concert("too-early", 61), Concert("history", 20), deleted, cancelled, pastStatus);
        await DbContext.SaveChangesAsync();
        var repository = new SqlConcertNotificationHistoryRepository(DbContext);
        await repository.AddAsync(new ConcertNotificationHistoryDo
        {
            ConcertId = "history", EventType = ConcertNotificationEventType.Updated, SentAt = now.AddDays(-1)
        });
        DbContext.ChangeTracker.Clear();

        var due = await repository.FindDueRemindersAsync(now);
        Assert.Equal(["stage-due", "boundary"], due.Select(c => c.Id));
        Assert.Equal("Berlin", due[0].Venue.City.Name);
        Assert.Empty(await repository.FindDueRemindersAsync(now, "history"));
        Assert.Single(await repository.FindDueRemindersAsync(now, "boundary"));
        Assert.Equal(ConcertNotificationEventType.Updated, (await DbContext.ConcertNotificationHistory.SingleAsync()).EventType);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(new ConcertNotificationHistoryDo
        {
            ConcertId = "missing", EventType = ConcertNotificationEventType.Reminder, SentAt = now
        }));
        await repository.AddAsync(new ConcertNotificationHistoryDo
        {
            ConcertId = "boundary", EventType = ConcertNotificationEventType.Reminder, SentAt = now
        });
        Assert.Empty(await repository.FindDueRemindersAsync(now, "boundary"));
        Assert.Equal(2, await DbContext.ConcertNotificationHistory.CountAsync());
    }
}


