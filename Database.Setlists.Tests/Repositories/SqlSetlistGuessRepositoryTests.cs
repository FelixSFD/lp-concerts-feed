using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Database.Tours;
using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.Data.MySqlClient;

namespace Database.Setlists.Tests.Repositories;

public class SqlSetlistGuessRepositoryTests : SetlistsDbIntegrationTestsBase
{
    private string _connectionString => DbContext.Database.GetConnectionString()
        ?? throw new InvalidOperationException("The test database connection string is not configured.");
    private ToursDbContext _tours = null!;
    private SetlistsDbContext _setlists => DbContext;
    private uint _songId;
    private uint _variantId;
    private uint _mashupId;

    /// <inheritdoc />
    protected override async Task InitializeDatabaseAsync()
    {
        _tours = CreateTours();
        await _tours.Database.MigrateAsync();
        await _setlists.Database.MigrateAsync();
        await _tours.SeedConcertTypes();

        var country = new CountryDo { IsoCode = "DEU", Name = "Germany", NativeName = "Deutschland" };
        var city = new CityDo { CountryCode = country.IsoCode, Country = country, Name = "Berlin", NativeName = "Berlin" };
        var venue = new VenueDo { CountryCode = country.IsoCode, Country = country, City = city, CurrentName = "Arena", TimeZone = "Europe/Berlin" };
        _tours.Venues.Add(venue);
        await _tours.SaveChangesAsync();
        _tours.Concerts.AddRange(
            new ConcertDo { Id = "concert", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow },
            new ConcertDo { Id = "other", ConcertTypeId = 1, VenueId = venue.Id, PostedStartTime = DateTime.UtcNow });
        await _tours.SaveChangesAsync();

        var song = new SongDo { Title = "Song", Album = new AlbumDo { Title = "Album" } };
        var variant = new SongVariantDo { Song = song, VariantName = "Variant" };
        var mashup = new SongMashupDo { Title = "Mashup", Songs = [] };
        _setlists.AddRange(song, variant, mashup);
        await _setlists.SaveChangesAsync();
        (_songId, _variantId, _mashupId) = (song.Id, variant.Id, mashup.Id);
        _setlists.ChangeTracker.Clear();
    }

    /// <inheritdoc />
    public override async Task DisposeAsync()
    {
        try
        {
            if (_tours is not null) await _tours.DisposeAsync();
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    [Fact]
    public async Task Guess_ReplacementStatusAndRestrictions()
    {
        var repository = new SqlSetlistGuessRepository(_setlists);
        var (created, isNew) = await repository.ReplaceAsync("concert", "user", Entries("user"), default);
        Assert.True(isNew);
        Assert.Equal(3, created.Entries.Count);
        AssertCatalogDetails(created);
        _setlists.ChangeTracker.Clear();
        var saved = await repository.GetAsync("concert", "user", default);
        Assert.Equal(new uint?[] { _songId, null, null }, saved!.Entries.OrderBy(e => e.Position).Select(e => e.SongId));
        AssertCatalogDetails(saved);
        Assert.Null(await repository.GetAsync("concert", "another-user", default));

        var reordered = Entries("user").Reverse().Select((e, i) => { e.Position = (uint)i; return e; }).ToArray();
        var (updated, createdAgain) = await repository.ReplaceAsync("concert", "user", reordered, default);
        Assert.False(createdAgain);
        Assert.NotNull(updated.UpdatedAt);
        AssertCatalogDetails(updated);
        _setlists.ChangeTracker.Clear();
        Assert.Equal(_mashupId, (await repository.GetAsync("concert", "user", default))!.Entries.OrderBy(e => e.Position).First().SongMashupId);

        var catalogSong = await _setlists.Songs.IgnoreAutoIncludes().Include(s => s.Album).SingleAsync(s => s.Id == _songId);
        catalogSong.Title = "Updated song";
        catalogSong.Album!.Title = "Updated album";
        await _setlists.SaveChangesAsync();
        _setlists.ChangeTracker.Clear();
        var refreshed = (await repository.GetAsync("concert", "user", default))!;
        Assert.Equal("Updated song", Assert.Single(refreshed.Entries, e => e.SongId.HasValue).Song!.Title);
        var refreshedVariant = Assert.Single(refreshed.Entries, e => e.SongVariantId.HasValue).SongVariant!;
        Assert.Equal("Updated song", refreshedVariant.Song.Title);
        Assert.Equal("Updated album", refreshedVariant.Song.Album!.Title);

        var song = await _setlists.Songs.IgnoreAutoIncludes().SingleAsync(s => s.Id == _songId);
        _setlists.Songs.Remove(song);
        AssertReferenceConflict(await Assert.ThrowsAsync<DbUpdateException>(() => _setlists.SaveChangesAsync()),
            1451, "FK_SetlistGuessEntry_");
        _setlists.ChangeTracker.Clear();
        var variant = await _setlists.SongVariants.IgnoreAutoIncludes().SingleAsync(v => v.Id == _variantId);
        _setlists.SongVariants.Remove(variant);
        AssertReferenceConflict(await Assert.ThrowsAsync<DbUpdateException>(() => _setlists.SaveChangesAsync()),
            1451, "FK_SetlistGuessEntry_");
        _setlists.ChangeTracker.Clear();
        var mashup = await _setlists.SongMashups.IgnoreAutoIncludes().SingleAsync(m => m.Id == _mashupId);
        _setlists.SongMashups.Remove(mashup);
        AssertReferenceConflict(await Assert.ThrowsAsync<DbUpdateException>(() => _setlists.SaveChangesAsync()),
            1451, "FK_SetlistGuessEntry_");
        _setlists.ChangeTracker.Clear();

        var concert = await _tours.Concerts.SingleAsync(c => c.Id == "concert");
        foreach (var status in new[] { ConcertDo.ConcertStatus.LiveRightNow, ConcertDo.ConcertStatus.Past, ConcertDo.ConcertStatus.Cancelled })
        {
            concert.Status = status;
            await _tours.SaveChangesAsync();
            await Assert.ThrowsAsync<GuessingClosedException>(() => repository.ReplaceAsync("concert", "user", Entries("user"), default));
            await Assert.ThrowsAsync<GuessingClosedException>(() => repository.DeleteAsync("concert", "user", default));
            Assert.NotNull(await repository.GetAsync("concert", "user", default));
        }
        concert.Status = ConcertDo.ConcertStatus.Planned;
        await _tours.SaveChangesAsync();
        await repository.ReplaceAsync("concert", "other-user", Entries("other-user"), default);
        Assert.True(await repository.DeleteAsync("concert", "user", default));
        Assert.False(await repository.DeleteAsync("concert", "user", default));
        Assert.NotNull(await repository.GetAsync("concert", "other-user", default));
        Assert.True(await repository.DeleteAsync("concert", "other-user", default));
        Assert.Empty(await _setlists.SetlistGuessEntries.ToListAsync());
        Assert.True((await repository.ReplaceAsync("concert", "other-user", Entries("other-user"), default)).Created);
    }

    [Fact]
    public async Task GetByConcertId_StreamsOnlyConcertGuessesWithCatalogDetails()
    {
        var repository = new SqlSetlistGuessRepository(_setlists);
        Assert.Empty(await repository.GetByConcertIdAsync("concert").ToListAsync());
        Assert.Empty(await repository.GetByConcertIdAsync("missing").ToListAsync());
        await repository.ReplaceAsync("concert", "user", Entries("user"), default);
        await repository.ReplaceAsync("concert", "other-user", Entries("other-user"), default);
        var otherEntries = Entries("third-user");
        foreach (var entry in otherEntries)
            entry.ConcertId = "other";
        await repository.ReplaceAsync("other", "third-user", otherEntries, default);
        _setlists.ChangeTracker.Clear();

        var guesses = await repository.GetByConcertIdAsync("concert").ToListAsync();

        Assert.Equal(2, guesses.Count);
        Assert.Equal(new[] { "other-user", "user" }, guesses.Select(g => g.UserId).OrderBy(id => id));
        Assert.All(guesses, guess =>
        {
            Assert.Equal("concert", guess.ConcertId);
            Assert.Equal(new uint[] { 0, 1, 2 }, guess.Entries.Select(e => e.Position).OrderBy(position => position));
            AssertCatalogDetails(guess);
        });
    }

    [Fact]
    public async Task GetByConcertId_PropagatesEnumerationCancellation()
    {
        var repository = new SqlSetlistGuessRepository(_setlists);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var enumerator = repository.GetByConcertIdAsync("concert").GetAsyncEnumerator(cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
    }

    [Fact]
    public async Task Designation_OnlyBelongsToConcert_AndBlocksDeletion()
    {
        var a = new SetlistDo { ConcertId = "concert", ConcertTitle = "Main", ConcertType = "Show", ConcertDate = DateTime.UtcNow };
        var b = new SetlistDo { ConcertId = "other", ConcertTitle = "Other", ConcertType = "Show", ConcertDate = DateTime.UtcNow };
        _setlists.Setlists.AddRange(a, b);
        await _setlists.SaveChangesAsync();
        var repo = new SqlSetlistGuessRepository(_setlists);
        await using var staleContext = CreateSetlists();
        var stale = await staleContext.Setlists.SingleAsync(s => s.Id == a.Id);
        Assert.False(await repo.SetEvaluationSetlistAsync("concert", b.Id, default));
        Assert.True(await repo.SetEvaluationSetlistAsync("concert", a.Id, default));
        Assert.True(await repo.SetEvaluationSetlistAsync("concert", a.Id, default));
        Assert.Equal(a.Id, await repo.GetEvaluationSetlistAsync("concert", default));
        stale.SetName = "Changed";
        staleContext.Setlists.Update(stale);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleContext.SaveChangesAsync());
        var replacement = new SetlistDo { ConcertId = "concert", ConcertTitle = "Replacement", ConcertType = "Show", ConcertDate = DateTime.UtcNow };
        _setlists.Setlists.Add(replacement);
        await _setlists.SaveChangesAsync();
        var duplicate = await Assert.ThrowsAsync<MySqlException>(() => _setlists.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE `Setlist` SET `IsMainSetlist` = TRUE WHERE `Id` = {replacement.Id}"));
        Assert.Equal(1062, duplicate.Number);
        Assert.Contains("IX_Setlist_EvaluationConcertId", duplicate.Message);
        Assert.True(await repo.SetEvaluationSetlistAsync("concert", replacement.Id, default));
        Assert.Equal(replacement.Id, await repo.GetEvaluationSetlistAsync("concert", default));
        Assert.True(await repo.SetEvaluationSetlistAsync("concert", a.Id, default));
        Assert.True(await repo.SetEvaluationSetlistAsync("other", b.Id, default));
        _setlists.ChangeTracker.Clear();
        var selected = await _setlists.Setlists.SingleAsync(s => s.Id == a.Id);
        _setlists.Setlists.Remove(selected);
        await Assert.ThrowsAsync<EvaluationSetlistInUseException>(() => _setlists.SaveChangesAsync());
        _setlists.ChangeTracker.Clear();
        selected = await _setlists.Setlists.SingleAsync(s => s.Id == a.Id);
        selected.ConcertId = "other";
        Assert.Throws<EvaluationSetlistInUseException>(() => _setlists.SaveChanges());
        _setlists.ChangeTracker.Clear();
        Assert.True(await repo.DeleteEvaluationSetlistAsync("concert", default));
        Assert.Null(await repo.GetEvaluationSetlistAsync("concert", default));
        Assert.False(await repo.DeleteEvaluationSetlistAsync("concert", default));
        await using var staleDeleteContext = CreateSetlists();
        var staleDelete = await staleDeleteContext.Setlists.SingleAsync(s => s.Id == replacement.Id);
        Assert.True(await repo.SetEvaluationSetlistAsync("concert", replacement.Id, default));
        Assert.Equal(replacement.Id, await repo.GetEvaluationSetlistAsync("concert", default));
        staleDeleteContext.Setlists.Remove(staleDelete);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleDeleteContext.SaveChangesAsync());
        var movable = await _setlists.Setlists.SingleAsync(s => s.Id == a.Id);
        movable.ConcertId = "other";
        await _setlists.SaveChangesAsync();
        _setlists.ChangeTracker.Clear();

        var another = new SetlistDo { ConcertId = "concert", ConcertTitle = "Another", ConcertType = "Show", ConcertDate = DateTime.UtcNow };
        _setlists.Setlists.Add(another);
        await _setlists.SaveChangesAsync();
        await using var firstContext = CreateSetlists();
        await using var secondContext = CreateSetlists();
        var results = await Task.WhenAll(
            new SqlSetlistGuessRepository(firstContext).SetEvaluationSetlistAsync("concert", replacement.Id, default),
            new SqlSetlistGuessRepository(secondContext).SetEvaluationSetlistAsync("concert", another.Id, default));
        Assert.All(results, Assert.True);
        Assert.Single(await _setlists.Setlists.AsNoTracking()
            .Where(s => s.ConcertId == "concert" && s.IsMainSetlist).ToListAsync());

        var migrator = _setlists.GetService<IMigrator>();
        await migrator.MigrateAsync("20260514104709_FixSongExtraRelationship");
        await migrator.MigrateAsync();
        _setlists.ChangeTracker.Clear();
        Assert.Null(await repo.GetEvaluationSetlistAsync("concert", default));
        Assert.Null(await repo.GetEvaluationSetlistAsync("other", default));
        Assert.Equal(4, await _setlists.Setlists.CountAsync());
    }

    [Fact]
    public async Task EmptyPositionsRoundTripAndBlockDowngradeWithoutDataLoss()
    {
        var repository = new SqlSetlistGuessRepository(_setlists);
        SetlistGuessEntryDo[] entries =
        [
            new() { ConcertId = "concert", UserId = "user", Position = 0 },
            new() { ConcertId = "concert", UserId = "user", Position = 1, SongId = _songId },
            new() { ConcertId = "concert", UserId = "user", Position = 2 }
        ];
        Assert.True(await repository.CatalogItemsExistAsync(entries, default));
        await repository.ReplaceAsync("concert", "user", entries, default);
        _setlists.ChangeTracker.Clear();
        var saved = (await repository.GetAsync("concert", "user", default))!.Entries.OrderBy(e => e.Position).ToArray();
        Assert.Equal(new uint?[] { null, _songId, null }, saved.Select(e => e.SongId));
        Assert.All(saved, entry => { Assert.Null(entry.SongVariantId); Assert.Null(entry.SongMashupId); });

        var migrator = _setlists.GetService<IMigrator>();
        await Assert.ThrowsAsync<MySqlException>(() => migrator.MigrateAsync("20261219191719_AddSetlistGuessing"));
        // Earlier downgrade steps may already have committed before the empty-position guard fails.
        await migrator.MigrateAsync();
        _setlists.ChangeTracker.Clear();
        Assert.Equal(3, (await repository.GetAsync("concert", "user", default))!.Entries.Count);
        var invalid = new[]
        {
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0,
                SongId = _songId, SongVariantId = _variantId }
        };
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.ReplaceAsync("concert", "user", invalid, default));
        _setlists.ChangeTracker.Clear();
        await repository.ReplaceAsync("concert", "user",
            [new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0 },
             new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 1 }], default);
        _setlists.ChangeTracker.Clear();
        Assert.Equal(2, (await repository.GetAsync("concert", "user", default))!.Entries.Count);

        await repository.ReplaceAsync("concert", "user", Entries("user"), default);
        await migrator.MigrateAsync("20261219191719_AddSetlistGuessing");
        await migrator.MigrateAsync();
        _setlists.ChangeTracker.Clear();
        Assert.Equal(3, (await repository.GetAsync("concert", "user", default))!.Entries.Count);
    }

    [Fact]
    public async Task ConstraintsRejectInvalidEntriesAndReplacementIsAtomic()
    {
        var repository = new SqlSetlistGuessRepository(_setlists);
        await repository.ReplaceAsync("concert", "user", Entries("user"), default);
        _setlists.ChangeTracker.Clear();
        var invalid = new[]
        {
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0, SongId = _songId },
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 1, SongId = _songId }
        };
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.ReplaceAsync("concert", "user", invalid, default));
        _setlists.ChangeTracker.Clear();
        Assert.Equal(3, (await repository.GetAsync("concert", "user", default))!.Entries.Count);
        var multipleTypes = new[]
        {
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0, SongId = _songId, SongVariantId = _variantId }
        };
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.ReplaceAsync("concert", "user", multipleTypes, default));
        _setlists.ChangeTracker.Clear();
        Assert.Equal(3, (await repository.GetAsync("concert", "user", default))!.Entries.Count);
        var missingSong = new[]
        {
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0, SongId = uint.MaxValue }
        };
        AssertReferenceConflict(await Assert.ThrowsAsync<DbUpdateException>(() => repository.ReplaceAsync("concert", "user", missingSong, default)),
            1452, "FK_SetlistGuessEntry_");
        _setlists.ChangeTracker.Clear();
        Assert.Equal(3, (await repository.GetAsync("concert", "user", default))!.Entries.Count);
        await Assert.ThrowsAsync<GuessConcertNotFoundException>(() => repository.GetAsync("missing", "user", default));

        await using var firstContext = CreateSetlists();
        await using var secondContext = CreateSetlists();
        var concurrent = await Task.WhenAll(
            new SqlSetlistGuessRepository(firstContext).ReplaceAsync("concert", "concurrent", Entries("concurrent"), default),
            new SqlSetlistGuessRepository(secondContext).ReplaceAsync("concert", "concurrent", Entries("concurrent"), default));
        Assert.Single(concurrent, result => result.Created);
        Assert.Equal(3, (await repository.GetAsync("concert", "concurrent", default))!.Entries.Count);

        var migrator = _setlists.GetService<IMigrator>();
        await migrator.MigrateAsync("20260514104709_FixSongExtraRelationship");
        await migrator.MigrateAsync();
        Assert.Empty(await _setlists.SetlistGuesses.ToListAsync());
    }

    [Fact]
    public async Task GuessWaitsForConcurrentConcertStatusChange()
    {
        await using var transaction = await _tours.Database.BeginTransactionAsync();
        await _tours.Database.ExecuteSqlRawAsync("UPDATE `Concert` SET `Status` = 1 WHERE `Id` = 'concert'");
        await using var otherContext = CreateSetlists();
        var repository = new SqlSetlistGuessRepository(otherContext);
        var pending = repository.ReplaceAsync("concert", "user", Entries("user"), default);
        Assert.NotSame(pending, await Task.WhenAny(pending, Task.Delay(250)));
        await transaction.CommitAsync();
        await Assert.ThrowsAsync<GuessingClosedException>(() => pending);
        Assert.Empty(await otherContext.SetlistGuesses.ToListAsync());
    }

    [Fact]
    public async Task GameResult_RoundTripsAndReplacesAtomically()
    {
        var repository = new SqlSetlistGameResultRepository(_setlists);
        var guesses = new SqlSetlistGuessRepository(_setlists);
        var prediction = Entries("user").Take(1).ToArray();
        var otherPrediction = Entries("other-user").Take(1).ToArray();
        await guesses.ReplaceAsync("concert", "user", prediction, default);
        await guesses.ReplaceAsync("concert", "other-user", otherPrediction, default);
        Assert.Null(await repository.GetAsync("concert", "user", default));
        await Assert.ThrowsAsync<SetlistGuessConflictException>(() =>
            repository.ReplaceAsync(GameResult("stale", "user", 5), Entries("user"), default));
        Assert.Null(await repository.GetAsync("concert", "user", default));
        await repository.ReplaceAsync(GameResult("first", "user", -3), prediction, default);
        await repository.ReplaceAsync(GameResult("other", "other-user", 8), otherPrediction, default);
        await Assert.ThrowsAsync<SetlistGuessConflictException>(() => guesses.ReplaceAsync("concert", "user", Entries("user"), default));
        await Assert.ThrowsAsync<SetlistGuessConflictException>(() => guesses.DeleteAsync("concert", "user", default));
        _setlists.ChangeTracker.Clear();
        var saved = (await repository.GetAsync("concert", "user", default))!;
        Assert.Equal(-3, saved.TotalScore);
        Assert.Equal(-3, Assert.Single(saved.Details).Score);

        var invalid = GameResult("invalid", "user", 10);
        invalid.Details.Single().RuleId = new string('x', 64);
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.ReplaceAsync(invalid, prediction, default));
        Assert.Equal(-3, (await repository.GetAsync("concert", "user", default))!.TotalScore);

        var next = GameResult("second", "user", 4);
        next.Details.Add(new SetlistGameResultDetailDo
        {
            ResultId = next.Id, EntryPosition = -1, Position = 0, RuleId = "header",
            Score = 2, CreatedAt = DateTimeOffset.UtcNow
        });
        await repository.ReplaceAsync(next, prediction, default);
        _setlists.ChangeTracker.Clear();
        var replaced = (await repository.GetAsync("concert", "user", default))!;
        Assert.Equal(4, replaced.TotalScore);
        Assert.Equal(saved.Id, replaced.Id);
        Assert.Equal(saved.CreatedAt, replaced.CreatedAt);
        Assert.NotNull(replaced.UpdatedAt);
        Assert.Equal(2, replaced.Details.Count);
        Assert.Equal("header", Assert.Single(replaced.Details, d => d.EntryPosition == -1).RuleId);
        Assert.Equal(8, (await repository.GetAsync("concert", "other-user", default))!.TotalScore);

        await using var first = CreateSetlists();
        await using var second = CreateSetlists();
        await Task.WhenAll(
            new SqlSetlistGameResultRepository(first).ReplaceAsync(GameResult("third", "user", 11), prediction, default),
            new SqlSetlistGameResultRepository(second).ReplaceAsync(GameResult("fourth", "user", 12), prediction, default));
        _setlists.ChangeTracker.Clear();
        Assert.Contains((await repository.GetAsync("concert", "user", default))!.TotalScore, new[] { 11, 12 });
        Assert.Equal(2, await _setlists.SetlistGameResults.CountAsync());
    }

    private static SetlistGameResultDo GameResult(string id, string userId, int score) => new()
    {
        Id = id, ConcertId = "concert", UserId = userId, TotalScore = score, CreatedAt = DateTimeOffset.UtcNow,
        Details = [new SetlistGameResultDetailDo
        {
            ResultId = id, EntryPosition = 0, Position = 0, RuleId = "rule",
            Score = score, WasSuccessful = false, CreatedAt = DateTimeOffset.UtcNow
        }]
    };

    private SetlistGuessEntryDo[] Entries(string userId) =>
    [
        new() { ConcertId = "concert", UserId = userId, Position = 0, SongId = _songId },
        new() { ConcertId = "concert", UserId = userId, Position = 1, SongVariantId = _variantId },
        new() { ConcertId = "concert", UserId = userId, Position = 2, SongMashupId = _mashupId }
    ];

    private static void AssertCatalogDetails(SetlistGuessDo guess)
    {
        var song = Assert.Single(guess.Entries, entry => entry.SongId.HasValue).Song!;
        var variant = Assert.Single(guess.Entries, entry => entry.SongVariantId.HasValue).SongVariant!;
        var mashup = Assert.Single(guess.Entries, entry => entry.SongMashupId.HasValue).SongMashup!;
        Assert.Equal("Song", song.Title);
        Assert.Equal("Album", song.Album!.Title);
        Assert.Equal("Variant", variant.VariantName);
        Assert.Equal("Song", variant.Song.Title);
        Assert.Equal("Album", variant.Song.Album!.Title);
        Assert.Equal("Mashup", mashup.Title);
    }

    private static void AssertReferenceConflict(DbUpdateException exception, int number, string constraint)
    {
        var mysql = Assert.IsType<MySqlException>(exception.InnerException);
        Assert.Equal(number, mysql.Number);
        Assert.Contains(constraint, mysql.Message);
    }

    private ToursDbContext CreateTours() => new(new DbContextOptionsBuilder<ToursDbContext>().UseMySQL(_connectionString).Options);
    private SetlistsDbContext CreateSetlists() => new(new DbContextOptionsBuilder<SetlistsDbContext>().UseMySQL(_connectionString).Options);
}
