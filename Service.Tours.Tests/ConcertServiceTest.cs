using Common.Database;
using Common.Database.Filter;
using Common.Database.Repositories;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using LPCalendar.DataStructure;
using LPCalendar.DataStructure.Tours;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Service.PushNotifications;
using Service.PushNotifications.Notifications;
using Service.Tours.Exceptions;

namespace Service.Tours.Tests;

public class ConcertServiceTest
{
    private readonly IConcertRepository _concertRepository;
    private readonly IConcertTypeRepository _concertTypeRepository;
    private readonly IUserConcertBookmarkRepository _userConcertBookmarkRepository;
    private readonly IPushNotificationQueue _notificationQueue;
    private readonly IOutputCacheStore _outputCacheStore = Substitute.For<IOutputCacheStore>();
    private readonly ConcertService _service;

    public ConcertServiceTest()
    {
        var logger = Substitute.For<ILogger<ConcertService>>();
        _concertRepository = Substitute.For<IConcertRepository>();
        _concertTypeRepository = Substitute.For<IConcertTypeRepository>();
        _userConcertBookmarkRepository = Substitute.For<IUserConcertBookmarkRepository>();
        _notificationQueue = Substitute.For<IPushNotificationQueue>();
        _service = new ConcertService(_concertRepository, _concertTypeRepository, _userConcertBookmarkRepository, _notificationQueue, _outputCacheStore, logger);
    }

    [Theory]
    [InlineData("Linkin Park", 1u)]
    [InlineData("Festival", 1337u)]
    public async Task CreateConcertType(string name, uint mockId)
    {
        var request = new CreateConcertTypeRequest
        {
            Name = name,
        };

        ConcertTypeDo? savedConcertType = null;
        _concertTypeRepository
            .When(r => r.Add(Arg.Is<ConcertTypeDo>(t => t.Id == 0 && t.Name == name)))
            .Do(cb =>
            {
                savedConcertType = cb.Arg<ConcertTypeDo>();
                savedConcertType.Id = mockId;
            });
        
        // call the service
        var createdType = await _service.CreateConcertTypeAsync(request);
        Assert.NotNull(createdType);
        Assert.Equal(mockId, createdType.Id);
        Assert.Equal(name, createdType.Name);
        Assert.NotNull(savedConcertType);
        Assert.Equal(mockId, savedConcertType.Id);
        Assert.Equal(name, savedConcertType.Name);
        
        // verify mock calls
        _concertTypeRepository
            .Received(1)
            .Add(Arg.Is<ConcertTypeDo>(t => t.Name == name));
        await _concertTypeRepository
            .Received(1)
            .SaveChangesAsync();
    }

    [Fact]
    public async Task GetConcertTypeAsync()
    {
        var mockType = new ConcertTypeDo
        {
            Id = 1337u,
            Name = "Linkin Park",
        };
        
        _concertTypeRepository
            .GetByPrimaryKeyAsync(Arg.Is<uint>(id => id == mockType.Id))
            .Returns(mockType);

        var result = await _service.GetConcertTypeAsync(mockType.Id);
        Assert.NotNull(result);
        Assert.Equal(mockType.Id, result.Id);
        Assert.Equal(mockType.Name, result.Name);
        
        await _concertTypeRepository
            .Received(1)
            .GetByPrimaryKeyAsync(Arg.Is<uint>(id => id == mockType.Id));
    }
    
    [Fact]
    public async Task GetConcertTypeAsync_NotFound()
    {
        _concertTypeRepository
            .GetByPrimaryKeyAsync(Arg.Any<uint>())
            .Returns((ConcertTypeDo?)null);

        var exception = await Assert.ThrowsAsync<ConcertTypeNotFoundException>(async () 
            => await _service.GetConcertTypeAsync(404u));
        Assert.Equal(404u, exception.TypeId);
        
        await _concertTypeRepository
            .Received(1)
            .GetByPrimaryKeyAsync(Arg.Any<uint>());
    }
    
    [Fact]
    public async Task GetConcertTypesAsync()
    {
        var mockType = new ConcertTypeDo
        {
            Id = 1337u,
            Name = "Linkin Park",
        };

        ConcertTypeDo[] mockTypes = [mockType];

        _concertTypeRepository
            .FindAsync(Arg.Any<IQueryFilter<ConcertTypeDo>>(), Arg.Any<IEnumerable<SortDescriptor>>(), Arg.Any<PaginationParams>(), Arg.Is<bool>(b => b == false), Arg.Any<CancellationToken>())
            .Returns(mockTypes.ToAsyncEnumerable());

        var results = await _service.GetConcertTypesAsync(CancellationToken.None).ToArrayAsync();
        Assert.NotNull(results);
        var result = Assert.Single(results);
        Assert.Equal(mockType.Id, result.Id);
        Assert.Equal(mockType.Name, result.Name);
        
        _concertTypeRepository
            .Received(1)
            .FindAsync(Arg.Any<IQueryFilter<ConcertTypeDo>>(), Arg.Any<IEnumerable<SortDescriptor>>(), Arg.Any<PaginationParams>(), Arg.Is<bool>(b => b == false), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateConcertAsync()
    {
        var mockConcertId = Guid.NewGuid().ToString();
        var mockConcertType = new ConcertTypeDo
        {
            Id = 1337u,
            Name = "Linkin Park",
        };
        var mockTour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = [],
        };
        var mockTourLegEu = new TourLegDo
        {
            Id = "europe-2025",
            TourId = mockTour.Id,
            Tour = mockTour,
            Name = "European Tour 2025",
        };
        mockTour.Legs.Add(mockTourLegEu);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland",
        };
        var cityMuc = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            Country = countryGer,
            Name = "Munich",
            NativeName = "München",
        };
        var mockVenue = new VenueDo
        {
            Id = 1900u,
            CountryCode = countryGer.IsoCode,
            CityId = cityMuc.Id,
            City = cityMuc,
            CurrentName = "Allianz Arena",
            TimeZone = "Europe/Berlin",
            Latitude = 12.34m,
            Longitude = 0.123m,
            Country = countryGer,
        };
        
        // setup mocks
        ConcertDo? savedConcert = null;
        _concertRepository
            .When(r => r.Add(Arg.Any<ConcertDo>()))
            .Do(cb =>
            {
                savedConcert = cb.Arg<ConcertDo>();
                savedConcert.Id = mockConcertId;
                savedConcert.Venue = mockVenue;
            });
        
        _concertRepository
            .GetByPrimaryKeyAsync(Arg.Is<string>(id => id == mockConcertId))
            .Returns((_) => Task.FromResult(savedConcert));
        
        // call the service
        var request = new CreateConcertRequestBo
        {
            TourId = mockTour.Id,
            TourLegId = mockTourLegEu.Id,
            ConcertTypeId = mockConcertType.Id,
            PostedStartTime = new DateTimeOffset(2026, 6, 30, 20, 0, 0, TimeSpan.FromHours(2)),
            MainStageTime = new DateTime(2026, 6, 30, 20, 25, 0),
            DoorsTime = new DateTime(2026, 6, 30, 16, 0, 0),
            LpuEarlyEntryTime = new DateTime(2026, 6, 30, 15, 30, 0),
            LpuEarlyEntryConfirmed = true,
            VenueId = mockVenue.Id,
            Status = ConcertDto.ConcertStatusValue.Past,
            ExpectedSetDurationMinutes = 120,
            CustomTitle = "Final Show of the tour",
            ScheduleImageFile = "test.jpg",
        };

        var createdConcert = await _service.CreateConcertAsync(request);
        Assert.NotNull(createdConcert);
        Assert.NotNull(savedConcert);
        Assert.Equal(mockConcertId, createdConcert.Id);
        Assert.Equal(mockTour.Id, createdConcert.TourId);
        Assert.Equal(mockTourLegEu.Id, createdConcert.TourLegId);
        Assert.Equal(mockConcertType.Id, createdConcert.ConcertTypeId);
        Assert.Equal(mockVenue.Id, createdConcert.VenueId);
        Assert.Equal(request.CustomTitle, createdConcert.CustomTitle);
        Assert.Equal(request.ScheduleImageFile, createdConcert.ScheduleImageFile);
        Assert.Equal(request.ExpectedSetDurationMinutes, createdConcert.ExpectedSetDurationMinutes);
        Assert.Equal(request.PostedStartTime, createdConcert.PostedStartTime);
        Assert.Equal(request.MainStageTime, createdConcert.MainStageTime);
        Assert.Equal(request.DoorsTime, createdConcert.DoorsTime);
        Assert.Equal(request.LpuEarlyEntryTime, createdConcert.LpuEarlyEntryTime);
        Assert.Equal(request.LpuEarlyEntryConfirmed, createdConcert.LpuEarlyEntryConfirmed);
        // TODO: fix mapping of status
        //Assert.Equal(request.Status, createdConcert.Status);
        
        // verify mock calls
        _concertRepository
            .Received(1)
            .Add(Arg.Any<ConcertDo>());
        await _concertRepository
            .Received(1)
            .SaveChangesAsync();
    }
    
    private static ConcertDo CreateMockConcert()
    {
        var mockConcertId = Guid.NewGuid().ToString();
        var mockConcertType = new ConcertTypeDo
        {
            Id = 1337u,
            Name = "Linkin Park",
        };
        var mockTour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = [],
        };
        var mockTourLegEu = new TourLegDo
        {
            Id = "europe-2025",
            TourId = mockTour.Id,
            Tour = mockTour,
            Name = "European Tour 2025",
        };
        mockTour.Legs.Add(mockTourLegEu);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland",
        };
        var cityMuc = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            Name = "Munich",
            NativeName = "München",
            Country = countryGer,
        };
        var mockVenue = new VenueDo
        {
            Id = 1900u,
            CountryCode = countryGer.IsoCode,
            CityId = cityMuc.Id,
            City = cityMuc,
            CurrentName = "Allianz Arena",
            TimeZone = "Europe/Berlin",
            Latitude = 12.34m,
            Longitude = 0.123m,
            Country = countryGer,
        };
        
        var mockConcert = new ConcertDo
        {
            Id = mockConcertId,
            TourId = mockTour.Id,
            TourLegId = mockTourLegEu.Id,
            ConcertTypeId = mockConcertType.Id,
            Type = mockConcertType,
            PostedStartTime = new DateTimeOffset(2026, 6, 30, 20, 0, 0, TimeSpan.FromHours(2)).UtcDateTime,
            MainStageTime = new DateTimeOffset(2026, 6, 30, 20, 25, 0, TimeSpan.FromHours(2)).UtcDateTime,
            DoorsTime = new DateTimeOffset(2026, 6, 30, 16, 0, 0, TimeSpan.FromHours(2)).UtcDateTime,
            LpuEarlyEntryTime = new DateTimeOffset(2026, 6, 30, 15, 30, 0, TimeSpan.FromHours(2)).UtcDateTime,
            LpuEarlyEntryConfirmed = true,
            VenueId = mockVenue.Id,
            Venue = mockVenue,
            Status = ConcertDo.ConcertStatus.Planned,
            ExpectedSetDurationMinutes = 120,
            CustomTitle = "Final Show of the tour",
            ScheduleImageFile = "test.jpg",
        };
        
        return mockConcert;
    }

    [Fact]
    public async Task UpdateConcertAsync()
    {
        var mockConcert = CreateMockConcert();

        var updateConcertRequest = new UpdateConcertRequestBo
        {
            PostedStartTime = mockConcert.PostedStartTime,
            DoorsTime = mockConcert.DoorsTime,
            LpuEarlyEntryTime = mockConcert.LpuEarlyEntryTime,
            LpuEarlyEntryConfirmed = mockConcert.LpuEarlyEntryConfirmed,
            VenueId = mockConcert.VenueId,
            ExpectedSetDurationMinutes = mockConcert.ExpectedSetDurationMinutes,
            CustomTitle = "updated title",
            ConcertTypeId = mockConcert.ConcertTypeId,
        };
        
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        _concertRepository
            .GetByPrimaryKeyWithoutReferencesAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        
        ConcertDo? savedConcert = null;
        _concertRepository
            .When(r => r.Update(Arg.Any<ConcertDo>()))
            .Do(cb =>
            {
                savedConcert = cb.Arg<ConcertDo>();
            });
        
        // call the service
        await _service.UpdateConcertAsync(mockConcert.Id, updateConcertRequest);
        Assert.NotNull(savedConcert);
        Assert.Equal(mockConcert.Id, savedConcert.Id);
        Assert.Equal("updated title", savedConcert.CustomTitle);
        
        // make sure schedule image file was not updated
        Assert.Equal(mockConcert.ScheduleImageFile, savedConcert.ScheduleImageFile);
        
        // verify mock calls
        _concertRepository
            .DidNotReceive()
            .Delete(Arg.Any<ConcertDo>());
        _concertRepository
            .Received(1)
            .Update(Arg.Is<ConcertDo>(c => c.Id == mockConcert.Id));
        await _concertRepository
            .Received(1)
            .SaveChangesAsync();
    }

    [Theory]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, false, false)]
    public async Task UpdateConcertAsync_QueuesOnlyChangedNonNullStageTimes(
        bool hadStageTime, bool hasStageTime, bool unchanged, bool shouldQueue)
    {
        var concert = CreateMockConcert();
        var oldTime = concert.MainStageTime!.Value;
        concert.MainStageTime = hadStageTime ? oldTime : null;
        var newTime = unchanged ? oldTime : oldTime.AddHours(1);
        var request = new UpdateConcertRequestBo
        {
            PostedStartTime = concert.PostedStartTime,
            VenueId = concert.VenueId,
            ConcertTypeId = concert.ConcertTypeId,
            MainStageTime = hasStageTime ? new DateTimeOffset(newTime, TimeSpan.Zero) : null
        };
        _concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concert.Id).Returns(concert);
        _concertRepository.GetByPrimaryKeyAsync(concert.Id).Returns(concert);

        await _service.UpdateConcertAsync(concert.Id, request);

        _notificationQueue.Received(shouldQueue ? 2 : 1).TryEnqueue(
            Arg.Any<BasePushNotification>(), Arg.Any<string?>());
        _notificationQueue.Received(shouldQueue ? 1 : 0).TryEnqueue(
            Arg.Is<StageTimeConfirmedNotification>(n => n.ConcertId == concert.Id &&
                n.MainStageTime == newTime && n.CityName == "Munich" && n.CountryName == "Germany" &&
                n.TimeZone.Id == "Europe/Berlin"), null);
        await _concertRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task UpdateConcertAsync_QueueFailureDoesNotFailSavedUpdate()
    {
        var concert = CreateMockConcert();
        var request = new UpdateConcertRequestBo
        {
            PostedStartTime = concert.PostedStartTime,
            VenueId = concert.VenueId,
            ConcertTypeId = concert.ConcertTypeId,
            MainStageTime = new DateTimeOffset(concert.MainStageTime!.Value.AddHours(1), TimeSpan.Zero)
        };
        _concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concert.Id).Returns(concert);
        _concertRepository.GetByPrimaryKeyAsync(concert.Id).Returns(concert);
        _notificationQueue.TryEnqueue(Arg.Any<StageTimeConfirmedNotification>())
            .Returns(_ => throw new InvalidOperationException("Queue failed"));

        var result = await _service.UpdateConcertAsync(concert.Id, request);

        Assert.Equal(concert.Id, result.Id);
        await _concertRepository.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task UpdateConcertAsync_QueuesAfterSaveAndReturnsWhenQueueRejects()
    {
        var concert = CreateMockConcert();
        var request = new UpdateConcertRequestBo
        {
            PostedStartTime = concert.PostedStartTime,
            VenueId = concert.VenueId,
            ConcertTypeId = concert.ConcertTypeId,
            MainStageTime = new DateTimeOffset(concert.MainStageTime!.Value.AddHours(1), TimeSpan.Zero)
        };
        _concertRepository.GetByPrimaryKeyWithoutReferencesAsync(concert.Id).Returns(concert);
        _concertRepository.GetByPrimaryKeyAsync(concert.Id).Returns(concert);
        var save = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _concertRepository.SaveChangesAsync().Returns(_ => save.Task);
        _notificationQueue.TryEnqueue(Arg.Any<BasePushNotification>()).Returns(false);

        var update = _service.UpdateConcertAsync(concert.Id, request);
        _notificationQueue.DidNotReceive().TryEnqueue(Arg.Any<BasePushNotification>(), Arg.Any<string?>());
        save.SetResult();
        var result = await update.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(concert.Id, result.Id);
        _notificationQueue.Received(1).TryEnqueue(Arg.Any<StageTimeConfirmedNotification>());
    }
    
    [Fact]
    public async Task DeleteConcertAsync_MarkDeletedOnly()
    {
        var mockConcert = CreateMockConcert();
        
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyWithoutReferencesAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        
        ConcertDo? savedConcert = null;
        _concertRepository
            .When(r => r.Update(Arg.Any<ConcertDo>()))
            .Do(cb =>
            {
                savedConcert = cb.Arg<ConcertDo>();
            });
        
        // call the service
        await _service.DeleteConcertAsync(mockConcert.Id);
        await Task.Delay(TimeSpan.FromSeconds(3));
        Assert.NotNull(savedConcert);
        Assert.Equal(mockConcert.Id, savedConcert.Id);
        var deletedAt = Assert.NotNull(savedConcert.DeletedAt);
        Assert.True(deletedAt <= DateTimeOffset.UtcNow);
        
        // verify mock calls
        _concertRepository
            .DidNotReceive()
            .Delete(Arg.Any<ConcertDo>());
        _concertRepository
            .Received(1)
            .Update(Arg.Is<ConcertDo>(c => c.Id == mockConcert.Id));
        await _concertRepository
            .Received(1)
            .SaveChangesAsync();
    }
    
    [Fact]
    public async Task DeleteConcertAsync_ActuallyRemoveFromDb()
    {
        var mockConcert = CreateMockConcert();
        
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyWithoutReferencesAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        
        // call the service
        await _service.DeleteConcertAsync(mockConcert.Id, true);
        
        // verify mock calls
        _concertRepository
            .Received(1)
            .Delete(Arg.Is<ConcertDo>(c => c.Id == mockConcert.Id));
        _concertRepository
            .DidNotReceive()
            .Update(Arg.Any<ConcertDo>());
        await _concertRepository
            .Received(1)
            .SaveChangesAsync();
    }

    [Fact]
    public async Task GetConcertById()
    {
        var mockConcert = CreateMockConcert();
        
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        
        // call the service
        var result = await _service.GetConcertByIdAsync(mockConcert.Id);
        Assert.NotNull(result);
        Assert.Equal(mockConcert.Id, result.Id);
        
        // verify mock calls
        await _concertRepository
            .Received(1)
            .GetByPrimaryKeyAsync(Arg.Is<string>(s => s == mockConcert.Id));
    }
    
    [Fact]
    public async Task GetConcertById_Deleted()
    {
        var mockConcert = CreateMockConcert();
        mockConcert.DeletedAt = new DateTimeOffset(2026, 6, 30, 20, 25, 0, TimeSpan.Zero);
        
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyAsync(Arg.Is<string>(s => s == mockConcert.Id))
            .Returns(mockConcert);
        
        // call the service
        var exception = await Assert.ThrowsAsync<ConcertNotFoundException>(async () => await _service.GetConcertByIdAsync(mockConcert.Id));
        Assert.Equal(mockConcert.Id, exception.ConcertId);
        
        // verify mock calls
        await _concertRepository
            .Received(1)
            .GetByPrimaryKeyAsync(Arg.Any<string>());
    }
    
    [Fact]
    public async Task GetConcertById_NotFound()
    {
        // setup mocks
        _concertRepository
            .GetByPrimaryKeyAsync(Arg.Any<string>())
            .Returns((ConcertDo?)null);
        
        // call the service
        var exception = await Assert.ThrowsAsync<ConcertNotFoundException>(async () => await _service.GetConcertByIdAsync("not-found"));
        Assert.Equal("not-found", exception.ConcertId);
        
        // verify mock calls
        await _concertRepository
            .Received(1)
            .GetByPrimaryKeyAsync(Arg.Any<string>());
    }

    [Theory]
    [InlineData(ConcertBookmark.BookmarkStatus.Bookmarked)]
    [InlineData(ConcertBookmark.BookmarkStatus.Attending)]
    [InlineData(ConcertBookmark.BookmarkStatus.None)]
    public async Task SetBookmarkForUserAtConcertAsync_New(ConcertBookmark.BookmarkStatus bookmarkStatus)
    {
        const string userId = "user-id";
        const string concertId = "concert-id";
        
        // call the service
        await _service.SetBookmarkForUserAtConcertAsync(userId, concertId, bookmarkStatus);
        
        // user had no bookmark on that concert yet. Expect the repo to add it
        _userConcertBookmarkRepository
            .Received(1)
            .Add(Arg.Is<UserConcertBookmarkDo>(bm => bm.UserId == userId && bm.ConcertId == concertId && bm.Status == bookmarkStatus.ToDo()));
        await _userConcertBookmarkRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
    
    [Theory]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, ConcertBookmark.BookmarkStatus.Bookmarked)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, ConcertBookmark.BookmarkStatus.Attending)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, ConcertBookmark.BookmarkStatus.None)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked, ConcertBookmark.BookmarkStatus.Bookmarked)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked, ConcertBookmark.BookmarkStatus.Attending)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked, ConcertBookmark.BookmarkStatus.None)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.None, ConcertBookmark.BookmarkStatus.Bookmarked)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.None, ConcertBookmark.BookmarkStatus.Attending)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.None, ConcertBookmark.BookmarkStatus.None)]
    public async Task SetBookmarkForUserAtConcertAsync_UpdateExisting(UserConcertBookmarkDo.BookmarkStatus bookmarkStatusOld, ConcertBookmark.BookmarkStatus bookmarkStatusNew)
    {
        const string userId = "user-id";
        const string concertId = "concert-id";
        
        // mack data
        var bookmark = new UserConcertBookmarkDo
        {
            UserId = userId,
            ConcertId = concertId,
            Status = bookmarkStatusOld
        };
        _userConcertBookmarkRepository
            .GetByUserIdAndConcertIdAsync(userId, concertId)
            .Returns(bookmark);
        
        // call the service
        await _service.SetBookmarkForUserAtConcertAsync(userId, concertId, bookmarkStatusNew);
        
        // user had no bookmark on that concert yet. Expect the repo to add it
        _userConcertBookmarkRepository
            .Received(1)
            .Update(Arg.Is<UserConcertBookmarkDo>(bm => bm.UserId == userId && bm.ConcertId == concertId && bm.Status == bookmarkStatusNew.ToDo()));
        await _userConcertBookmarkRepository
            .Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}