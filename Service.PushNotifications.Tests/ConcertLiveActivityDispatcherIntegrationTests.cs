using Common.Database.Tests;
using Database.Tours;
using Database.Tours.DataObjects;
using dotAPNS;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using LPCalendar.DataStructure.Tours;
using Xunit;

namespace Service.PushNotifications.Tests;

public class ConcertLiveActivityDispatcherIntegrationTests : DbIntegrationTestsBase<ToursDbContext>
{
    protected override ToursDbContext CreateDbContext(DbContextOptions<ToursDbContext> options) => new(options);

    [Theory]
    [InlineData(ApnsResponseReason.Unregistered)]
    [InlineData(ApnsResponseReason.BadDeviceToken)]
    public async Task ProcessesLatestRevision_Retries_AndDoesNotAcknowledgeRotatedTokens(ApnsResponseReason invalidReason)
    {
        var clock = new TestClock { Now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero) };
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo { CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin" };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo { Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = clock.Now.UtcDateTime });
        DbContext.ConcertLiveStatuses.Add(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, CurrentSongTitle = "Song", Revision = 1, UpdatedAt = clock.Now
        });
        DbContext.ConcertLiveActivityRegistrations.Add(new ConcertLiveActivityRegistrationDo
        {
            Id = "registration", ConcertId = "concert", Token = "AABB", SecretHash = new byte[32],
            CreatedAt = clock.Now, ExpiresAt = clock.Now.AddHours(8), Version = 1
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var sender = new TestSender();
        var dispatcher = new ConcertLiveActivityDispatcher(DbContext, sender, clock, NullLogger<ConcertLiveActivityDispatcher>.Instance);
        sender.Response = ApnsResponse.Error(ApnsResponseReason.TooManyRequests, "rate limited");
        await dispatcher.ProcessBatchAsync();
        var afterFailure = await DbContext.ConcertLiveActivityRegistrations.AsNoTracking().SingleAsync();
        Assert.Equal(0, afterFailure.LastDeliveredRevision);
        Assert.Equal(1, afterFailure.FailedAttempts);
        Assert.NotNull(afterFailure.NextAttemptAt);
        await dispatcher.ProcessBatchAsync();
        Assert.Equal(1, sender.Count);

        clock.Now = clock.Now.AddSeconds(3);
        sender.Response = ApnsResponse.Successful();
        sender.OnSend = async () =>
        {
            // Simulate a client rotating its token while APNs is processing the old one.
            await DbContext.ConcertLiveActivityRegistrations.Where(r => r.Id == "registration")
                .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Token, "CCDD")
                    .SetProperty(r => r.Version, r => r.Version + 1));
        };
        await dispatcher.ProcessBatchAsync();
        var rotated = await DbContext.ConcertLiveActivityRegistrations.AsNoTracking().SingleAsync();
        Assert.Equal("CCDD", rotated.Token);
        Assert.Equal(0, rotated.LastDeliveredRevision);
        Assert.Null(rotated.LeaseOwner);

        sender.OnSend = null;
        clock.Now = clock.Now.AddSeconds(3);
        await dispatcher.ProcessBatchAsync();
        var delivered = await DbContext.ConcertLiveActivityRegistrations.AsNoTracking().SingleAsync();
        Assert.Equal(1, delivered.LastDeliveredRevision);
        Assert.Equal("CCDD", sender.LastToken);
        await dispatcher.ProcessBatchAsync();
        Assert.Equal(3, sender.Count);

        DbContext.ConcertLiveActivityRegistrations.Add(new ConcertLiveActivityRegistrationDo
        {
            Id = "invalid", ConcertId = "concert", Token = "EEFF", SecretHash = new byte[32],
            CreatedAt = clock.Now, ExpiresAt = clock.Now.AddHours(8), Version = 1
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        sender.Response = ApnsResponse.Error(invalidReason, invalidReason.ToString());
        clock.Now = clock.Now.AddSeconds(2);
        await dispatcher.ProcessBatchAsync();
        Assert.False(await DbContext.ConcertLiveActivityRegistrations.AnyAsync(r => r.Id == "invalid"));
        Assert.True(await DbContext.ConcertLiveActivityRegistrations.AnyAsync(r => r.Id == "registration"));

        sender.Response = ApnsResponse.Successful();
        await DbContext.ConcertLiveStatuses.Where(s => s.ConcertId == "concert")
            .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.Status, ConcertLivePhase.Finished)
                .SetProperty(s => s.Revision, 2));
        clock.Now = clock.Now.AddSeconds(2);
        await dispatcher.ProcessBatchAsync();
        Assert.Equal(ConcertLivePhaseBo.Finished, sender.LastStatus);
        Assert.Empty(await DbContext.ConcertLiveActivityRegistrations.ToListAsync());
    }

    [Fact]
    public async Task ConcurrentWorkers_SendOnlyOncePerRegistration()
    {
        var clock = new TestClock { Now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero) };
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo { CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin" };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo { Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = clock.Now.UtcDateTime });
        DbContext.ConcertLiveStatuses.Add(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, Revision = 1, UpdatedAt = clock.Now
        });
        DbContext.ConcertLiveActivityRegistrations.Add(new ConcertLiveActivityRegistrationDo
        {
            Id = "registration", ConcertId = "concert", Token = "AABB", SecretHash = new byte[32],
            CreatedAt = clock.Now, ExpiresAt = clock.Now.AddHours(8), Version = 1
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sender = new TestSender { OnSend = async () => { started.SetResult(); await release.Task; } };
        var first = new ConcertLiveActivityDispatcher(DbContext, sender, clock, NullLogger<ConcertLiveActivityDispatcher>.Instance);
        var options = new DbContextOptionsBuilder<ToursDbContext>().UseMySQL(DbContext.Database.GetConnectionString()!).Options;
        await using var otherDb = new ToursDbContext(options);
        var second = new ConcertLiveActivityDispatcher(otherDb, sender, clock, NullLogger<ConcertLiveActivityDispatcher>.Instance);
        var firstBatch = first.ProcessBatchAsync();
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await second.ProcessBatchAsync();
            Assert.Equal(1, sender.Count);
        }
        finally
        {
            release.TrySetResult();
            await firstBatch;
        }
        Assert.Equal(1, (await otherDb.ConcertLiveActivityRegistrations.AsNoTracking().SingleAsync()).LastDeliveredRevision);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class TestSender : ILiveActivityApnsSender
    {
        public ApnsResponse Response { get; set; } = ApnsResponse.Successful();
        public Func<Task>? OnSend { get; set; }
        public int Count { get; private set; }
        public string? LastToken { get; private set; }
        public ConcertLivePhaseBo LastStatus { get; private set; }

        public async Task<ApnsResponse> SendAsync(string activityToken, ConcertLiveStatusBo status,
            DateTimeOffset timestamp, bool sandbox, CancellationToken cancellationToken = default)
        {
            Count++;
            LastToken = activityToken;
            LastStatus = status.Status;
            if (OnSend is not null) await OnSend();
            return Response;
        }
    }
}



