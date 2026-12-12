using Common.Database;
using Common.Database.Repositories;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;

namespace Database.Tours.Tests.Repositories;

public class SqlConcertRepositoryTest : ToursDbIntegrationTestsBase
{
    private static readonly DateTimeOffset TestNow = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeProvider TestTimeProvider = new FixedTimeProvider(TestNow);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    [Fact]
    public async Task GetTourLegByIdAsync()
    {
        var firstTour = new TourDo
        {
            Id = "first-tour",
            Name = "First Tour",
            Legs = [new TourLegDo { TourId = "first-tour", Id = "eu", Name = "European Tour" }]
        };
        var secondTour = new TourDo
        {
            Id = "second-tour",
            Name = "Second Tour",
            Legs = [new TourLegDo { TourId = "second-tour", Id = "us", Name = "North American Tour" }]
        };
        DbContext.Tours.AddRange(firstTour, secondTour);
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var repository = new SqlTourRepository(DbContext);
        var firstLeg = await repository.GetTourLegByIdAsync(firstTour.Id, "eu");
        Assert.NotNull(firstLeg);
        Assert.Equal(firstTour.Id, firstLeg.TourId);
        Assert.Equal("eu", firstLeg.Id);
        Assert.Equal("European Tour", firstLeg.Name);

        var secondLeg = await repository.GetTourLegByIdAsync(secondTour.Id, "us");
        Assert.NotNull(secondLeg);
        Assert.Equal(secondTour.Id, secondLeg.TourId);
        Assert.Equal("us", secondLeg.Id);
        Assert.Equal("North American Tour", secondLeg.Name);

        Assert.Null(await repository.GetTourLegByIdAsync(firstTour.Id, "us"));
        Assert.Null(await repository.GetTourLegByIdAsync(firstTour.Id, "missing"));
        Assert.Null(await repository.GetTourLegByIdAsync("missing", "eu"));
    }

    [Fact]
    public async Task StatsQueries_SelectCompleteScopesAndLoadReferences()
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo
        {
            CountryCode = country.IsoCode, Country = country, City = city,
            CurrentName = "Arena", TimeZone = "Europe/Berlin",
            PreviousNames = [new PreviousVenueNameDo { Name = "Old Arena", From = new DateOnly(2000, 1, 1) }]
        };
        DbContext.Venues.Add(venue);
        DbContext.Tours.Add(new TourDo { Id = "stats-tour", Name = "Tour", Legs = [] });
        await DbContext.SaveChangesAsync();

        for (var i = 0; i < 105; i++)
            DbContext.Concerts.Add(new ConcertDo
            {
                Id = $"stats-{i:D3}", TourId = "stats-tour", VenueId = venue.Id,
                ConcertTypeId = 1, PostedStartTime = new DateTime(2020, 1, 1)
            });
        DbContext.Concerts.AddRange(
            new ConcertDo { Id = "stats-no-tour", VenueId = venue.Id, ConcertTypeId = 1, PostedStartTime = new DateTime(2020, 1, 1) },
            new ConcertDo { Id = "stats-future", TourId = "stats-tour", VenueId = venue.Id, ConcertTypeId = 1, PostedStartTime = new DateTime(2100, 1, 1) },
            new ConcertDo { Id = "stats-deleted", TourId = "stats-tour", VenueId = venue.Id, ConcertTypeId = 1, PostedStartTime = new DateTime(2020, 1, 1), DeletedAt = DateTimeOffset.UtcNow });
        DbContext.ConcertBookmarks.AddRange(
            new UserConcertBookmarkDo { UserId = "user", ConcertId = "stats-000", Status = UserConcertBookmarkDo.BookmarkStatus.Attending },
            new UserConcertBookmarkDo { UserId = "user", ConcertId = "stats-future", Status = UserConcertBookmarkDo.BookmarkStatus.Attending },
            new UserConcertBookmarkDo { UserId = "user", ConcertId = "stats-deleted", Status = UserConcertBookmarkDo.BookmarkStatus.Attending },
            new UserConcertBookmarkDo { UserId = "user", ConcertId = "stats-001", Status = UserConcertBookmarkDo.BookmarkStatus.Bookmarked });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var repository = new SqlConcertRepository(DbContext);
        var tourConcerts = await repository.GetConcertsForStatsAsync("stats-tour").ToArrayAsync();
        Assert.Equal(106, tourConcerts.Length);
        Assert.DoesNotContain(tourConcerts, c => c.Id == "stats-deleted");
        Assert.All(tourConcerts, c => Assert.Equal("stats-tour", c.TourId));
        var sample = tourConcerts.First();
        Assert.Equal("Tour", sample.Tour?.Name);
        Assert.Equal("Germany", sample.Venue.City.Country.Name);
        Assert.Equal("Old Arena", Assert.Single(sample.Venue.PreviousNames).Name);
        Assert.NotNull(sample.Type);

        Assert.Equal(107, (await repository.GetConcertsForStatsAsync(null).ToArrayAsync()).Length);
        DbContext.ChangeTracker.Clear();
        var attended = await repository.GetAttendedConcertsForAsync("user").ToArrayAsync();
        var attendedConcert = Assert.Single(attended);
        Assert.Equal("stats-000", attendedConcert.Id);
        Assert.Equal("Tour", attendedConcert.Tour?.Name);
        Assert.Equal("Germany", attendedConcert.Venue.City.Country.Name);
        Assert.Equal("Old Arena", Assert.Single(attendedConcert.Venue.PreviousNames).Name);

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.GetConcertsForStatsAsync(null, cancellation.Token).ToArrayAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(205)]
    public async Task FindAllWithReferencesAsync_ReturnsEveryNonDeletedConcertOnce(int count)
    {
        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo
        {
            CountryCode = country.IsoCode, Country = country, City = city,
            CurrentName = "Arena", TimeZone = "Europe/Berlin"
        };
        DbContext.Venues.Add(venue);
        await DbContext.SaveChangesAsync();

        for (var i = 0; i < count; i++)
        {
            DbContext.Concerts.Add(new ConcertDo
            {
                Id = $"show-{i:D4}",
                VenueId = venue.Id,
                ConcertTypeId = 1,
                PostedStartTime = new DateTime(2020, 1, 1).AddDays(count - 1 - i),
                Status = ConcertDo.ConcertStatus.Past
            });
        }
        DbContext.Concerts.Add(new ConcertDo
        {
            Id = "deleted",
            VenueId = venue.Id,
            ConcertTypeId = 1,
            PostedStartTime = new DateTime(2020, 1, 1),
            DeletedAt = DateTimeOffset.UtcNow
        });
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        var repository = new SqlConcertRepository(DbContext);
        var concerts = await repository.FindAllWithReferencesAsync(CancellationToken.None).ToArrayAsync();

        var expectedIds = Enumerable.Range(0, count).Select(i => $"show-{i:D4}");
        Assert.Equal(expectedIds, concerts.Select(c => c.Id).OrderBy(id => id));
        Assert.Equal(concerts.Select(c => c.PostedStartTime).Order(), concerts.Select(c => c.PostedStartTime));
        Assert.All(concerts, concert =>
        {
            Assert.Equal("Arena", concert.Venue.CurrentName);
            Assert.Equal("Berlin", concert.Venue.City.Name);
            Assert.Equal("Germany", concert.Venue.Country.Name);
            Assert.NotNull(concert.Type);
        });

        if (count > 100)
        {
            using var cancellation = new CancellationTokenSource();
            var seen = 0;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            {
                await foreach (var concert in repository.FindAllWithReferencesAsync(cancellation.Token))
                {
                    if (++seen == 101)
                        await cancellation.CancelAsync();
                }
            });
            Assert.Equal(101, seen);
        }
    }

    [Fact]
    public async Task FindAllWithReferencesAsync_ObservesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var repository = new SqlConcertRepository(DbContext);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await repository.FindAllWithReferencesAsync(cancellation.Token).ToArrayAsync(cancellation.Token));
    }

    [Fact]
    public async Task GetByIdAsync()
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = []
        };

        var tourLegEu = new TourLegDo
        {
            TourId = tour.Id,
            Name = "European Tour",
            Id = "eu-1"
        };
        tour.Legs.Add(tourLegEu);
        
        var tourLegUs = new TourLegDo
        {
            TourId = tour.Id,
            Name = "North American Tour",
            Id = "us-1"
        };
        tour.Legs.Add(tourLegUs);
        
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        var stateBy = new StateDo
        {
            CountryCode = countryGer.IsoCode,
            Code = "BY",
            Name = "Bavaria",
            NativeName = "Bayern",
            Country = countryGer
        };
        var cityAux = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Name = "Augsburg",
            NativeName = "Augschburg",
            State = stateBy,
            Country = countryGer
        };
        var venue = new VenueDo
        {
            Id = 1,
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Country = countryGer,
            State = stateBy,
            City = cityAux,
            TimeZone = "Europe/Berlin",
            CurrentName = "WWK Arena"
        };
        venueRepo.Add(venue);
        
        await venueRepo.SaveChangesAsync();

        var concert = new ConcertDo
        {
            Id = "munich-2026-06-11",
            TourId = tour.Id,
            TourLegId = tourLegEu.Id,
            Type = concertType,
            VenueId = venue.Id,
            PostedStartTime = new DateTimeOffset(2026, 6, 11, 20, 0, 0, TimeSpan.FromHours(2)).UtcDateTime,
            DoorsTime = new DateTimeOffset(2026, 6, 11, 17, 30, 0, TimeSpan.FromHours(2)).UtcDateTime,
            MainStageTime = new DateTimeOffset(2026, 6, 11, 20, 55, 0, TimeSpan.FromHours(2)).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Past,
            LpuEarlyEntryConfirmed = true,
        };
        
        concertRepo.Add(concert);
        await concertRepo.SaveChangesAsync();
        
        var retrievedConcert = await concertRepo.GetByPrimaryKeyAsync(concert.Id);
        Assert.NotNull(retrievedConcert);
        AssertConcertsEqual(concert, retrievedConcert);
    }
    
    
    [Fact]
    public async Task GetConcerts_WithPaginationAndFilter()
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);
        var countryRepo = new SqlCountryRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour-2",
            Name = "From Zero World Tour 2",
            Legs = []
        };
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show 2"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        var countryUs = new CountryDo
        {
            IsoCode = "USA",
            Name = "United States",
            NativeName = "United States"
        };
        countryRepo.Add(countryGer);
        countryRepo.Add(countryUs);

        var venueGer = new VenueDo
        {
            Id = 10,
            CountryCode = countryGer.IsoCode,
            Country = countryGer,
            City = new CityDo
            {
                CountryCode = countryGer.IsoCode,
                Name = "Munich",
                NativeName = "München",
                Country = countryGer
            },
            TimeZone = "Europe/Berlin",
            CurrentName = "Olympiahalle"
        };
        var venueUs = new VenueDo
        {
            Id = 11,
            CountryCode = countryUs.IsoCode,
            Country = countryUs,
            City = new CityDo
            {
                CountryCode = countryUs.IsoCode,
                Name = "New York",
                NativeName = "New York",
                Country = countryUs
            },
            TimeZone = "America/New_York",
            CurrentName = "Barclays Center"
        };
        venueRepo.Add(venueGer);
        venueRepo.Add(venueUs);

        var concert1 = new ConcertDo
        {
            Id = "concert-2026-05-01",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueGer.Id,
            PostedStartTime = new DateTimeOffset(2026, 5, 1, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };
        var concert2 = new ConcertDo
        {
            Id = "concert-2026-06-01",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueGer.Id,
            PostedStartTime = new DateTimeOffset(2026, 6, 1, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };
        var concert3 = new ConcertDo
        {
            Id = "concert-2026-07-01",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueUs.Id,
            PostedStartTime = new DateTimeOffset(2026, 7, 1, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };

        concertRepo.Add(concert1);
        concertRepo.Add(concert2);
        concertRepo.Add(concert3);
        await concertRepo.SaveChangesAsync();

        // 1. No pagination params - default pagination
        var defaultPage = await concertRepo.GetConcertsAsync(CancellationToken.None);
        Assert.Equal(3, defaultPage.TotalCount);
        var defaultList = await defaultPage.Results.ToListAsync();
        Assert.Equal(3, defaultList.Count);
        Assert.Contains(defaultList, c => c.Id == concert1.Id);
        Assert.Contains(defaultList, c => c.Id == concert2.Id);
        Assert.Contains(defaultList, c => c.Id == concert3.Id);

        // 2. Page 1: Skip = 0, Take = 2, sorted by date asc
        var page1 = await concertRepo.GetConcertsAsync(
            CancellationToken.None,
            orderBy: [new SortDescriptor("date")],
            paginationParams: new PaginationParams(0, 2));
        Assert.Equal(3, page1.TotalCount);
        var page1List = await page1.Results.ToListAsync();
        Assert.Equal(2, page1List.Count);
        Assert.Equal(concert1.Id, page1List[0].Id);
        Assert.Equal(concert2.Id, page1List[1].Id);
        Assert.NotNull(page1List[0].Venue);
        Assert.NotNull(page1List[0].Type);

        // 3. Page 2: Skip = 2, Take = 2, sorted by date asc
        var page2 = await concertRepo.GetConcertsAsync(
            CancellationToken.None,
            orderBy: [new SortDescriptor("date")],
            paginationParams: new PaginationParams(2, 2));
        Assert.Equal(3, page2.TotalCount);
        var page2List = await page2.Results.ToListAsync();
        Assert.Single(page2List);
        Assert.Equal(concert3.Id, page2List[0].Id);

        // 4. Page out of bounds: Skip = 4, Take = 2
        var emptyPage = await concertRepo.GetConcertsAsync(
            CancellationToken.None,
            orderBy: [new SortDescriptor("date")],
            paginationParams: new PaginationParams(4, 2));
        Assert.Equal(3, emptyPage.TotalCount);
        var emptyPageList = await emptyPage.Results.ToListAsync();
        Assert.Empty(emptyPageList);

        // 5. Pagination with filter: CountryCode = "GER", Page 1: Skip = 0, Take = 1
        var gerPage1 = await concertRepo.GetConcertsAsync(
            CancellationToken.None,
            filter: new Filters.ConcertFilter { CountryCode = "GER" },
            orderBy: [new SortDescriptor("date")],
            paginationParams: new PaginationParams(0, 1));
        Assert.Equal(2, gerPage1.TotalCount);
        var gerPage1List = await gerPage1.Results.ToListAsync();
        Assert.Single(gerPage1List);
        Assert.Equal(concert1.Id, gerPage1List[0].Id);

        // 6. Pagination with filter: CountryCode = "GER", Page 2: Skip = 1, Take = 1
        var gerPage2 = await concertRepo.GetConcertsAsync(
            CancellationToken.None,
            filter: new Filters.ConcertFilter { CountryCode = "GER" },
            orderBy: [new SortDescriptor("date")],
            paginationParams: new PaginationParams(1, 1));
        Assert.Equal(2, gerPage2.TotalCount);
        var gerPage2List = await gerPage2.Results.ToListAsync();
        Assert.Single(gerPage2List);
        Assert.Equal(concert2.Id, gerPage2List[0].Id);
    }
    
    
    [Fact]
    public async Task GetOnThisDay()
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);
        var countryRepo = new SqlCountryRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour-2",
            Name = "From Zero World Tour 2",
            Legs = []
        };
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show 2"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        var countryUs = new CountryDo
        {
            IsoCode = "USA",
            Name = "United States",
            NativeName = "United States"
        };
        countryRepo.Add(countryGer);
        countryRepo.Add(countryUs);

        var venueGer = new VenueDo
        {
            Id = 10,
            CountryCode = countryGer.IsoCode,
            Country = countryGer,
            City = new CityDo
            {
                CountryCode = countryGer.IsoCode,
                Name = "Munich",
                NativeName = "München",
                Country = countryGer
            },
            TimeZone = "Europe/Berlin",
            CurrentName = "Olympiahalle"
        };
        var venueUs = new VenueDo
        {
            Id = 11,
            CountryCode = countryUs.IsoCode,
            Country = countryUs,
            City = new CityDo
            {
                CountryCode = countryUs.IsoCode,
                Name = "New York",
                NativeName = "New York",
                Country = countryUs
            },
            TimeZone = "America/New_York",
            CurrentName = "Barclays Center"
        };
        venueRepo.Add(venueGer);
        venueRepo.Add(venueUs);

        var concert1 = new ConcertDo
        {
            Id = "concert-2026-05-11",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueGer.Id,
            PostedStartTime = new DateTimeOffset(2026, 5, 11, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };
        var concert2 = new ConcertDo
        {
            Id = "concert-2026-06-01",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueGer.Id,
            PostedStartTime = new DateTimeOffset(2026, 6, 1, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };
        var concert3 = new ConcertDo
        {
            Id = "concert-2025-06-01",
            TourId = tour.Id,
            Type = concertType,
            VenueId = venueUs.Id,
            PostedStartTime = new DateTimeOffset(2025, 6, 1, 20, 0, 0, TimeSpan.Zero).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Planned,
        };

        concertRepo.Add(concert1);
        concertRepo.Add(concert2);
        concertRepo.Add(concert3);
        await concertRepo.SaveChangesAsync();

        // check month 06 and day 01 -> 2 results
        var concerts = await concertRepo.GetOnThisDay(CancellationToken.None, 6, 1).ToArrayAsync();
        Assert.Equal(2, concerts.Length);
        Assert.Contains(concerts, c => c.Id == concert2.Id);
        Assert.Contains(concerts, c => c.Id == concert3.Id);
        
        // check month 05 and day 11 -> 1 result
        concerts = await concertRepo.GetOnThisDay(CancellationToken.None, 5, 11).ToArrayAsync();
        Assert.Single(concerts);
        Assert.Contains(concerts, c => c.Id == concert1.Id);
        
        // check month 01 and day 31 -> 0 results
        concerts = await concertRepo.GetOnThisDay(CancellationToken.None, 1, 31).ToArrayAsync();
        Assert.Empty(concerts);
    }
    
    
    [Fact]
    public async Task GetByWikiPageIdAsync()
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = []
        };

        var tourLegEu = new TourLegDo
        {
            TourId = tour.Id,
            Name = "European Tour",
            Id = "eu-1"
        };
        tour.Legs.Add(tourLegEu);
        
        var tourLegUs = new TourLegDo
        {
            TourId = tour.Id,
            Name = "North American Tour",
            Id = "us-1"
        };
        tour.Legs.Add(tourLegUs);
        
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        var stateBy = new StateDo
        {
            CountryCode = countryGer.IsoCode,
            Code = "BY",
            Name = "Bavaria",
            NativeName = "Bayern",
            Country = countryGer
        };
        var cityAux = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Name = "Augsburg",
            NativeName = "Augschburg",
            State = stateBy,
            Country = countryGer
        };
        var venue = new VenueDo
        {
            Id = 1,
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Country = countryGer,
            State = stateBy,
            City = cityAux,
            TimeZone = "Europe/Berlin",
            CurrentName = "WWK Arena"
        };
        venueRepo.Add(venue);
        
        await venueRepo.SaveChangesAsync();

        var concert = new ConcertDo
        {
            Id = "munich-2026-06-11",
            TourId = tour.Id,
            TourLegId = tourLegEu.Id,
            Type = concertType,
            VenueId = venue.Id,
            PostedStartTime = new DateTimeOffset(2026, 6, 11, 20, 0, 0, TimeSpan.FromHours(2)).UtcDateTime,
            DoorsTime = new DateTimeOffset(2026, 6, 11, 17, 30, 0, TimeSpan.FromHours(2)).UtcDateTime,
            MainStageTime = new DateTimeOffset(2026, 6, 11, 20, 55, 0, TimeSpan.FromHours(2)).UtcDateTime,
            Status = ConcertDo.ConcertStatus.Past,
            LpuEarlyEntryConfirmed = true,
            LinkinpediaUrl = "https://linkinpedia.com/page/Live:20260611"
        };
        
        concertRepo.Add(concert);
        await concertRepo.SaveChangesAsync();
        
        var retrievedConcert = await concertRepo.GetConcertsByWikiPageId("Live:20260611").FirstOrDefaultAsync();
        Assert.NotNull(retrievedConcert);
        AssertConcertsEqual(concert, retrievedConcert);
    }

    [Fact]
    public async Task GetUpcomingBookmarkedConcertsForAsync_NothingBookmarked()
    {
        var concertRepo = new SqlConcertRepository(DbContext, TestTimeProvider);
        
        var concertId = "test-concert-1234";
        await CreateSampleConcert(concertId);

        var retrievedConcerts = await concertRepo.GetUpcomingBookmarkedConcertsForAsync("test-user", UserConcertBookmarkDo.BookmarkStatus.Attending).ToArrayAsync();
        Assert.Empty(retrievedConcerts);
    }
    
    [Fact]
    public async Task GetUpcomingBookmarkedConcertsForAsync_Bookmarked()
    {
        var concertRepo = new SqlConcertRepository(DbContext, TestTimeProvider);
        var concertBookmarkRepo = new SqlUserConcertBookmarkRepository(DbContext);
        
        var concertId = "test-concert-1234";
        var userId = "test-user";
        await CreateSampleConcert(concertId);
        
        var concert = await concertRepo.GetByPrimaryKeyAsync(concertId);
        Assert.NotNull(concert);
        concertBookmarkRepo.Add(new UserConcertBookmarkDo
        {
            UserId = userId,
            ConcertId = concertId,
            Concert = concert,
            Status = UserConcertBookmarkDo.BookmarkStatus.Bookmarked
        });
        await concertBookmarkRepo.SaveChangesAsync();

        var retrievedConcerts = await concertRepo.GetUpcomingBookmarkedConcertsForAsync("test-user", UserConcertBookmarkDo.BookmarkStatus.Attending).ToArrayAsync();
        Assert.Empty(retrievedConcerts);
        
        retrievedConcerts = await concertRepo.GetUpcomingBookmarkedConcertsForAsync("test-user", UserConcertBookmarkDo.BookmarkStatus.Bookmarked).ToArrayAsync();
        Assert.Single(retrievedConcerts);
    }

    [Theory]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending)]
    public async Task GetUpcomingBookmarkedConcertsForAsync_FiltersByComputedEndTimeAndSortsByPostedStartAscending(
        UserConcertBookmarkDo.BookmarkStatus status)
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var concertRepo = new SqlConcertRepository(DbContext, TestTimeProvider);
        var concertBookmarkRepo = new SqlUserConcertBookmarkRepository(DbContext);
        var userId = "test-user";
        var nowUtc = TestNow.UtcDateTime;

        await AddDummyConcertAsync("inc-unk", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-60));
        await AddDummyConcertAsync("exc-unk", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-150));
        await AddDummyConcertAsync("inc-known", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(240), mainStageTime: nowUtc.AddMinutes(-170), expectedSetDurationMinutes: 180);
        await AddDummyConcertAsync("exc-known", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(300), mainStageTime: nowUtc.AddMinutes(-80), expectedSetDurationMinutes: 60);
        await AddDummyConcertAsync("exc-stage", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(180), mainStageTime: nowUtc.AddMinutes(-180), expectedSetDurationMinutes: 60);
        await AddDummyConcertAsync("inc-future-1", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(30));
        await AddDummyConcertAsync("inc-future-2", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(90));
        await AddDummyConcertAsync("unknown-just-before-end", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-120).AddSeconds(1));
        await AddDummyConcertAsync("unknown-at-end", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-120));
        await AddDummyConcertAsync("known-just-before-end", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-60).AddSeconds(1), expectedSetDurationMinutes: 60);
        await AddDummyConcertAsync("known-at-end", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(-60), expectedSetDurationMinutes: 60);
        await AddDummyConcertAsync("other-user-only", venue.Id, concertType.Id, tour.Id, leg.Id,
            postedStartTime: nowUtc.AddMinutes(10));

        foreach (var concertId in new[] { "inc-unk", "exc-unk", "inc-known", "exc-known", "exc-stage", "inc-future-1", "inc-future-2", "unknown-just-before-end", "unknown-at-end", "known-just-before-end", "known-at-end" })
        {
            var concert = await concertRepo.GetByPrimaryKeyAsync(concertId);
            Assert.NotNull(concert);
            concertBookmarkRepo.Add(new UserConcertBookmarkDo
            {
                UserId = userId,
                ConcertId = concertId,
                Concert = concert,
                Status = status
            });
        }

        var concertForOtherUser = await concertRepo.GetByPrimaryKeyAsync("other-user-only");
        Assert.NotNull(concertForOtherUser);
        concertBookmarkRepo.Add(new UserConcertBookmarkDo
        {
            UserId = "other-user",
            ConcertId = "other-user-only",
            Concert = concertForOtherUser,
            Status = status
        });

        await concertBookmarkRepo.SaveChangesAsync();

        var retrievedConcerts = await concertRepo
            .GetUpcomingBookmarkedConcertsForAsync(userId, status)
            .ToArrayAsync();

        Assert.Equal(["unknown-just-before-end", "inc-unk", "known-just-before-end", "inc-future-1", "inc-future-2", "inc-known"], retrievedConcerts.Select(c => c.Id));
    }

    [Fact]
    public async Task GetChangedAfter_ReturnsConcertsCreatedAfterTimestamp()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var concertCreatedAfter = await AddDummyConcertAsync(
            "concert-created-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(2),
            updatedAt: null);

        await AddDummyConcertAsync(
            "concert-created-before",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-2),
            updatedAt: null);

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetChangedAfter(threshold).ToListAsync();

        var result = Assert.Single(results);
        Assert.Equal(concertCreatedAfter.Id, result.Id);
    }

    [Fact]
    public async Task GetChangedAfter_ReturnsConcertsUpdatedAfterTimestamp()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var concertUpdatedAfter = await AddDummyConcertAsync(
            "concert-updated-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-5),
            updatedAt: threshold.AddHours(1));

        await AddDummyConcertAsync(
            "concert-updated-before",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-5),
            updatedAt: threshold.AddHours(-1));

        await AddDummyConcertAsync(
            "concert-not-updated",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-5),
            updatedAt: null);

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetChangedAfter(threshold).ToListAsync();

        var result = Assert.Single(results);
        Assert.Equal(concertUpdatedAfter.Id, result.Id);
    }

    [Fact]
    public async Task GetChangedAfter_ReturnsDeletedConcertsIfChangedAfterTimestamp()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var deletedAndUpdatedAfter = await AddDummyConcertAsync(
            "concert-del-updated-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-5),
            updatedAt: threshold.AddHours(1),
            deletedAt: threshold.AddHours(2));

        var deletedAndCreatedAfter = await AddDummyConcertAsync(
            "concert-del-created-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(1),
            updatedAt: null,
            deletedAt: threshold.AddHours(2));

        var deletedBefore = await AddDummyConcertAsync(
            "concert-del-before",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-5),
            updatedAt: threshold.AddHours(-3),
            deletedAt: threshold.AddHours(-1));

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetChangedAfter(threshold).ToListAsync();

        Assert.Equal(2, results.Count);
        Assert.Contains(results, c => c.Id == deletedAndUpdatedAfter.Id);
        Assert.Contains(results, c => c.Id == deletedAndCreatedAfter.Id);
        Assert.DoesNotContain(results, c => c.Id == deletedBefore.Id);
    }

    [Fact]
    public async Task GetChangedAfter_BoundaryAndEdgeCases()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        // Created exactly at threshold -> excluded (strict >)
        await AddDummyConcertAsync(
            "created-exact-threshold",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold,
            updatedAt: null);

        // Updated exactly at threshold -> excluded (strict >)
        await AddDummyConcertAsync(
            "updated-exact-threshold",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-2),
            updatedAt: threshold);

        // Created 1 second after threshold -> included
        var createdJustAfter = await AddDummyConcertAsync(
            "created-just-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddSeconds(1),
            updatedAt: null);

        // Updated 1 second after threshold -> included
        var updatedJustAfter = await AddDummyConcertAsync(
            "updated-just-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-2),
            updatedAt: threshold.AddSeconds(1));

        var concertRepo = new SqlConcertRepository(DbContext);

        // Test boundary matches
        var results = await concertRepo.GetChangedAfter(threshold).ToListAsync();
        Assert.Equal(2, results.Count);
        Assert.Contains(results, c => c.Id == createdJustAfter.Id);
        Assert.Contains(results, c => c.Id == updatedJustAfter.Id);

        // Future threshold -> returns empty
        var futureResults = await concertRepo.GetChangedAfter(threshold.AddDays(10)).ToListAsync();
        Assert.Empty(futureResults);
    }

    [Fact]
    public async Task GetChangedAfter_IncludesAllReferences()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var concert = await AddDummyConcertAsync(
            "concert-refs",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(1));

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetChangedAfter(threshold).ToListAsync();

        var retrieved = Assert.Single(results);
        Assert.Equal(concert.Id, retrieved.Id);
        Assert.NotNull(retrieved.Tour);
        Assert.Equal(tour.Id, retrieved.Tour.Id);
        Assert.NotNull(retrieved.TourLeg);
        Assert.Equal(leg.Id, retrieved.TourLeg.Id);
        Assert.NotNull(retrieved.Type);
        Assert.Equal(concertType.Id, retrieved.Type.Id);
        Assert.NotNull(retrieved.Venue);
        Assert.Equal(venue.Id, retrieved.Venue.Id);
        Assert.NotNull(retrieved.Venue.City);
        Assert.NotNull(retrieved.Venue.State);
        Assert.NotNull(retrieved.Venue.Country);
    }

    [Fact]
    public async Task GetDeletedAfter_ReturnsConcertsDeletedAfterTimestamp()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var deletedAfter = await AddDummyConcertAsync(
            "del-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-3),
            deletedAt: threshold.AddHours(1));

        await AddDummyConcertAsync(
            "not-del",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-3),
            deletedAt: null);

        await AddDummyConcertAsync(
            "del-before",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-3),
            deletedAt: threshold.AddHours(-1));

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetDeletedAfter(threshold).ToListAsync();

        var result = Assert.Single(results);
        Assert.Equal(deletedAfter.Id, result.Id);
    }

    [Fact]
    public async Task GetDeletedAfter_ExcludesConcertsCreatedAfterTimestamp()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        // Created after threshold and deleted after threshold -> excluded (CreatedAt <= timestamp is false)
        await AddDummyConcertAsync(
            "created-after-del-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(1),
            deletedAt: threshold.AddHours(2));

        // Created before threshold and deleted after threshold -> included
        var createdBeforeDelAfter = await AddDummyConcertAsync(
            "created-before-del-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-1),
            deletedAt: threshold.AddHours(2));

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetDeletedAfter(threshold).ToListAsync();

        var result = Assert.Single(results);
        Assert.Equal(createdBeforeDelAfter.Id, result.Id);
    }

    [Fact]
    public async Task GetDeletedAfter_BoundaryAndEdgeCases()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        // Created exactly at threshold, deleted after threshold -> included (CreatedAt <= threshold)
        var createdExactThreshold = await AddDummyConcertAsync(
            "created-exact-del-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold,
            deletedAt: threshold.AddHours(1));

        // Created before threshold, deleted exactly at threshold -> excluded (strict DeletedAt > threshold)
        await AddDummyConcertAsync(
            "created-before-del-exact",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-1),
            deletedAt: threshold);

        // Created before threshold, deleted 1 second after threshold -> included
        var delJustAfter = await AddDummyConcertAsync(
            "del-just-after",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-1),
            deletedAt: threshold.AddSeconds(1));

        var concertRepo = new SqlConcertRepository(DbContext);

        // Test boundary matches
        var results = await concertRepo.GetDeletedAfter(threshold).ToListAsync();
        Assert.Equal(2, results.Count);
        Assert.Contains(results, c => c.Id == createdExactThreshold.Id);
        Assert.Contains(results, c => c.Id == delJustAfter.Id);

        // Future threshold -> returns empty
        var futureResults = await concertRepo.GetDeletedAfter(threshold.AddDays(10)).ToListAsync();
        Assert.Empty(futureResults);
    }

    [Fact]
    public async Task GetDeletedAfter_IncludesAllReferences()
    {
        var (tour, leg, concertType, venue) = await SeedBaseDataAsync();
        var threshold = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        var concert = await AddDummyConcertAsync(
            "del-refs",
            venue.Id,
            concertType.Id,
            tour.Id,
            leg.Id,
            createdAt: threshold.AddHours(-2),
            deletedAt: threshold.AddHours(1));

        var concertRepo = new SqlConcertRepository(DbContext);
        var results = await concertRepo.GetDeletedAfter(threshold).ToListAsync();

        var retrieved = Assert.Single(results);
        Assert.Equal(concert.Id, retrieved.Id);
        Assert.NotNull(retrieved.Tour);
        Assert.Equal(tour.Id, retrieved.Tour.Id);
        Assert.NotNull(retrieved.TourLeg);
        Assert.Equal(leg.Id, retrieved.TourLeg.Id);
        Assert.NotNull(retrieved.Type);
        Assert.Equal(concertType.Id, retrieved.Type.Id);
        Assert.NotNull(retrieved.Venue);
        Assert.Equal(venue.Id, retrieved.Venue.Id);
        Assert.NotNull(retrieved.Venue.City);
        Assert.NotNull(retrieved.Venue.State);
        Assert.NotNull(retrieved.Venue.Country);
    }

    private async Task<(TourDo Tour, TourLegDo TourLeg, ConcertTypeDo ConcertType, VenueDo Venue)> SeedBaseDataAsync()
    {
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);
        var countryRepo = new SqlCountryRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = []
        };

        var tourLegEu = new TourLegDo
        {
            TourId = tour.Id,
            Name = "European Tour",
            Id = "eu-1"
        };
        tour.Legs.Add(tourLegEu);
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        countryRepo.Add(countryGer);

        var stateBy = new StateDo
        {
            CountryCode = countryGer.IsoCode,
            Code = "BY",
            Name = "Bavaria",
            NativeName = "Bayern",
            Country = countryGer
        };
        var cityAux = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Name = "Augsburg",
            NativeName = "Augschburg",
            State = stateBy,
            Country = countryGer
        };
        var venue = new VenueDo
        {
            Id = 1,
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Country = countryGer,
            State = stateBy,
            City = cityAux,
            TimeZone = "Europe/Berlin",
            CurrentName = "WWK Arena"
        };
        venueRepo.Add(venue);

        await DbContext.SaveChangesAsync();

        return (tour, tourLegEu, concertType, venue);
    }

    private async Task<ConcertDo> AddDummyConcertAsync(
        string id,
        uint venueId,
        uint concertTypeId,
        string? tourId = null,
        string? tourLegId = null,
        DateTime? postedStartTime = null,
        DateTime? mainStageTime = null,
        uint expectedSetDurationMinutes = 0,
        DateTimeOffset? createdAt = null,
        DateTimeOffset? updatedAt = null,
        DateTimeOffset? deletedAt = null)
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concert = new ConcertDo
        {
            Id = id,
            TourId = tourId,
            TourLegId = tourLegId,
            ConcertTypeId = concertTypeId,
            VenueId = venueId,
            PostedStartTime = postedStartTime ?? new DateTime(2026, 6, 11, 20, 0, 0, DateTimeKind.Utc),
            MainStageTime = mainStageTime,
            ExpectedSetDurationMinutes = expectedSetDurationMinutes,
            Status = ConcertDo.ConcertStatus.Planned,
            CreatedAt = createdAt ?? DateTimeOffset.UtcNow,
            UpdatedAt = updatedAt,
            DeletedAt = deletedAt
        };

        concertRepo.Add(concert);
        await concertRepo.SaveChangesAsync();
        return concert;
    }


    private static void AssertConcertsEqual(ConcertDo expected, ConcertDo actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.CustomTitle, actual.CustomTitle);
        Assert.Equal(expected.TourId, actual.TourId);
        Assert.Equal(expected.TourLegId, actual.TourLegId);
        Assert.Equal(expected.VenueId, actual.VenueId);
        Assert.Equal(expected.PostedStartTime, actual.PostedStartTime);
        Assert.Equal(expected.DoorsTime, actual.DoorsTime);
        Assert.Equal(expected.MainStageTime, actual.MainStageTime);
        Assert.Equal(expected.LpuEarlyEntryConfirmed, actual.LpuEarlyEntryConfirmed);
        Assert.Equal(expected.LpuEarlyEntryTime, actual.LpuEarlyEntryTime);
        Assert.Equal(expected.ConcertTypeId, actual.ConcertTypeId);
        Assert.Equal(expected.Status, actual.Status);
        Assert.Equal(expected.ScheduleImageFile, actual.ScheduleImageFile);
        Assert.Equal(expected.ExpectedSetDurationMinutes, actual.ExpectedSetDurationMinutes);
    }


    private async Task CreateSampleConcert(string concertId, DateTime? postedStartTime = null,
        DateTime? mainStageTime = null, uint expectedSetDurationMinutes = 0)
    {
        var concertRepo = new SqlConcertRepository(DbContext);
        var concertTypeRepo = new SqlConcertTypeRepository(DbContext);
        var venueRepo = new SqlVenueRepository(DbContext);
        var tourRepo = new SqlTourRepository(DbContext);

        var tour = new TourDo
        {
            Id = "fz-world-tour",
            Name = "From Zero World Tour",
            Legs = []
        };

        var tourLegEu = new TourLegDo
        {
            TourId = tour.Id,
            Name = "European Tour",
            Id = "eu-1"
        };
        tour.Legs.Add(tourLegEu);
        
        var tourLegUs = new TourLegDo
        {
            TourId = tour.Id,
            Name = "North American Tour",
            Id = "us-1"
        };
        tour.Legs.Add(tourLegUs);
        
        tourRepo.Add(tour);

        var concertType = new ConcertTypeDo
        {
            Name = "Linkin Park Show"
        };
        concertTypeRepo.Add(concertType);

        var countryGer = new CountryDo
        {
            IsoCode = "GER",
            Name = "Germany",
            NativeName = "Deutschland"
        };
        var stateBy = new StateDo
        {
            CountryCode = countryGer.IsoCode,
            Code = "BY",
            Name = "Bavaria",
            NativeName = "Bayern",
            Country = countryGer
        };
        var cityAux = new CityDo
        {
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Name = "Augsburg",
            NativeName = "Augschburg",
            State = stateBy,
            Country = countryGer
        };
        var venue = new VenueDo
        {
            Id = 1,
            CountryCode = countryGer.IsoCode,
            StateCode = stateBy.Code,
            Country = countryGer,
            State = stateBy,
            City = cityAux,
            TimeZone = "Europe/Berlin",
            CurrentName = "WWK Arena"
        };
        venueRepo.Add(venue);
        
        await venueRepo.SaveChangesAsync();

        var concert = new ConcertDo
        {
            Id = concertId,
            TourId = tour.Id,
            TourLegId = tourLegEu.Id,
            Type = concertType,
            VenueId = venue.Id,
            PostedStartTime = postedStartTime ?? TestNow.UtcDateTime.AddDays(1),
            DoorsTime = (postedStartTime ?? TestNow.UtcDateTime.AddDays(1)).AddHours(-2.5),
            MainStageTime = mainStageTime,
            ExpectedSetDurationMinutes = expectedSetDurationMinutes,
            Status = ConcertDo.ConcertStatus.Planned,
            LpuEarlyEntryConfirmed = true,
        };
        
        concertRepo.Add(concert);
        await concertRepo.SaveChangesAsync();
    }
}