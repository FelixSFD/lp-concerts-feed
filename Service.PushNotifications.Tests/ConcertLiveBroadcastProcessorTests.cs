using Database.Tours;
using Database.Tours.DataObjects;
using LPCalendar.DataStructure.Tours;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Service.PushNotifications.Notifications;
using Xunit;

namespace Service.PushNotifications.Tests;

public sealed class ConcertLiveBroadcastProcessorTests : Common.Database.Tests.DbIntegrationTestsBase<ToursDbContext>
{
    protected override ToursDbContext CreateDbContext(DbContextOptions<ToursDbContext> options) => new(options);

    [Fact]
    public async Task ProcessBatch_CreatesChannelAnnouncesAndPublishesInitialStatus()
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo
        {
            CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin"
        };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo
        {
            Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow,
            Status = ConcertDo.ConcertStatus.LiveRightNow
        });
        DbContext.ConcertLiveBroadcasts.Add(new ConcertLiveBroadcastDo
        {
            Id = "broadcast", ConcertId = "concert", CreatedAt = DateTimeOffset.UtcNow
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var apns = Substitute.For<IApnsBroadcastClient>();
        apns.CreateChannelAsync(Arg.Any<CancellationToken>()).Returns("channel-id");
        var pushSender = Substitute.For<IPushNotificationSender>();
        pushSender.SendNotificationToAllAsync(Arg.Any<LiveActivityChannelAvailableNotification>(), Arg.Any<CancellationToken>())
            .Returns(true);
        var processor = new ConcertLiveBroadcastProcessor(DbContext, apns, pushSender, TimeProvider.System,
            NullLogger<ConcertLiveBroadcastProcessor>.Instance);

        await processor.ProcessBatchAsync(CancellationToken.None);

        var status = await DbContext.ConcertLiveStatuses.SingleAsync();
        Assert.Equal("channel-id", status.BroadcastChannelId);
        Assert.Equal(ConcertLivePhase.Planned, status.Status);
        var broadcast = await DbContext.ConcertLiveBroadcasts.SingleAsync();
        Assert.Equal("channel-id", broadcast.ChannelId);
        Assert.NotNull(broadcast.AnnouncedAt);
        Assert.Equal(0, broadcast.LastDeliveredRevision);
        Assert.Null(broadcast.LeaseOwner);
        await apns.Received(1).SendAsync("channel-id", Arg.Is<ConcertLiveStatusBo>(s =>
            s.ConcertId == "concert" && s.Revision == 0 && s.Status == ConcertLivePhaseBo.Planned),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await pushSender.Received(1).SendNotificationToAllAsync(
            Arg.Is<LiveActivityChannelAvailableNotification>(n => n.ConcertId == "concert" && n.ChannelId == "channel-id"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessBatch_RetriesFailedBroadcastAndReleasesLease()
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo
        {
            CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin"
        };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo
        {
            Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow,
            Status = ConcertDo.ConcertStatus.LiveRightNow
        });
        DbContext.ConcertLiveStatuses.Add(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Running, Revision = 1,
            BroadcastChannelId = "channel-id", UpdatedAt = DateTimeOffset.UtcNow
        });
        DbContext.ConcertLiveBroadcasts.Add(new ConcertLiveBroadcastDo
        {
            Id = "broadcast", ConcertId = "concert", CreatedAt = DateTimeOffset.UtcNow,
            ChannelId = "channel-id", AnnouncedAt = DateTimeOffset.UtcNow, LastDeliveredRevision = 0
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var apns = Substitute.For<IApnsBroadcastClient>();
        apns.SendAsync(Arg.Any<string>(), Arg.Any<ConcertLiveStatusBo>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(_ => throw new HttpRequestException("temporary APNs failure"));
        var pushSender = Substitute.For<IPushNotificationSender>();
        var processor = new ConcertLiveBroadcastProcessor(DbContext, apns, pushSender, TimeProvider.System,
            NullLogger<ConcertLiveBroadcastProcessor>.Instance);

        await processor.ProcessBatchAsync(CancellationToken.None);

        var broadcast = await DbContext.ConcertLiveBroadcasts.SingleAsync();
        Assert.Equal(1, broadcast.FailedAttempts);
        Assert.True(broadcast.NextAttemptAt > DateTimeOffset.UtcNow);
        Assert.Null(broadcast.LeaseOwner);
        Assert.Equal(0, broadcast.LastDeliveredRevision);
    }

    [Fact]
    public async Task ProcessBatch_SendsFinalStatusAndDeletesChannel()
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo
        {
            CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin"
        };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();
        DbContext.Concerts.Add(new ConcertDo
        {
            Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow,
            Status = ConcertDo.ConcertStatus.LiveRightNow
        });
        DbContext.ConcertLiveStatuses.Add(new ConcertLiveStatusDo
        {
            ConcertId = "concert", Status = ConcertLivePhase.Finished, Revision = 2,
            BroadcastChannelId = "channel-id", UpdatedAt = DateTimeOffset.UtcNow
        });
        DbContext.ConcertLiveBroadcasts.Add(new ConcertLiveBroadcastDo
        {
            Id = "broadcast", ConcertId = "concert", CreatedAt = DateTimeOffset.UtcNow,
            ChannelId = "channel-id", AnnouncedAt = DateTimeOffset.UtcNow, LastDeliveredRevision = 1
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var apns = Substitute.For<IApnsBroadcastClient>();
        var processor = new ConcertLiveBroadcastProcessor(DbContext, apns, Substitute.For<IPushNotificationSender>(),
            TimeProvider.System, NullLogger<ConcertLiveBroadcastProcessor>.Instance);

        await processor.ProcessBatchAsync(CancellationToken.None);

        var broadcast = await DbContext.ConcertLiveBroadcasts.SingleAsync();
        Assert.NotNull(broadcast.ClosedAt);
        Assert.Null(broadcast.LeaseOwner);
        await apns.Received(1).SendAsync("channel-id", Arg.Is<ConcertLiveStatusBo>(s =>
            s.Status == ConcertLivePhaseBo.Finished && s.Revision == 2), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await apns.Received(1).DeleteChannelAsync("channel-id", Arg.Any<CancellationToken>());
    }
}



