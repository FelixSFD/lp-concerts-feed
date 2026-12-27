using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using NSubstitute;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists.Tests;

public class SetlistGuessServiceTests
{
    private readonly ISetlistGuessRepository _repository = Substitute.For<ISetlistGuessRepository>();
    private readonly ISetlistRepository _setlistRepository = Substitute.For<ISetlistRepository>();
    private readonly IConcertRepository _concertRepository = Substitute.For<IConcertRepository>();

    [Fact]
    public async Task Replace_MapsOrderedTypesAndAllowsSameIdAcrossTypes()
    {
        _concertRepository.GetByPrimaryKeyAsync("concert", Arg.Any<CancellationToken>())
            .Returns(OpenConcert("concert"));
        _repository.CatalogItemsExistAsync(Arg.Any<IReadOnlyCollection<SetlistGuessEntryDo>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((SavedGuess(), true));
        var service = CreateService();
        SetlistGuessSelectionBo[] items =
        [
            new(SetlistGuessEntryType.Song, 1),
            new(SetlistGuessEntryType.Variant, 1),
            new(SetlistGuessEntryType.Mashup, 2)
        ];

        var (guess, created) = await service.ReplaceAsync("concert", "user", items, CancellationToken.None);

        Assert.True(created);
        AssertSavedGuess(guess);
        await _repository.Received(1).ReplaceAsync("concert", "user",
            Arg.Is<IReadOnlyList<SetlistGuessEntryDo>>(entries =>
                entries.Count == 3 && entries[0].Position == 0 && entries[0].SongId == 1 &&
                entries[1].Position == 1 && entries[1].SongVariantId == 1 &&
                entries[2].Position == 2 && entries[2].SongMashupId == 2),
            CancellationToken.None);
    }

    [Fact]
    public async Task Get_MapsSavedGuessAndPreservesMissingResult()
    {
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(SavedGuess());
        var service = CreateService();

        AssertSavedGuess((await service.GetAsync("concert", "user", CancellationToken.None))!);
        Assert.Null(await service.GetAsync("concert", "other", CancellationToken.None));
    }

    [Fact]
    public async Task GetByConcertId_MapsEachGuessWithoutBuffering()
    {
        var first = SavedGuess();
        var second = SavedGuess();
        second.UserId = "other-user";
        second.Entries.Add(new SetlistGuessEntryDo
        {
            ConcertId = "concert", UserId = "other-user", Position = 3, SongId = 1, SongVariantId = 2
        });
        _repository.GetByConcertIdAsync("concert").Returns(StreamGuesses(first, second));
        var stream = CreateService().GetByConcertIdAsync("concert");

        _repository.DidNotReceive().GetByConcertIdAsync(Arg.Any<string>());
        await using var enumerator = stream.GetAsyncEnumerator();
        Assert.True(await enumerator.MoveNextAsync());
        AssertSavedGuess(enumerator.Current);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await enumerator.MoveNextAsync());
        _repository.Received(1).GetByConcertIdAsync("concert");
    }

    [Fact]
    public async Task GetByConcertId_MapsMultipleUsersAndEmptyStream()
    {
        var first = SavedGuess();
        var second = SavedGuess();
        second.UserId = "other-user";
        _repository.GetByConcertIdAsync("concert").Returns(StreamGuesses(first, second));
        _repository.GetByConcertIdAsync("missing").Returns(StreamGuesses());
        var service = CreateService();

        var guesses = new List<SetlistGuessBo>();
        await foreach (var guess in service.GetByConcertIdAsync("concert"))
            guesses.Add(guess);

        Assert.Equal(2, guesses.Count);
        AssertSavedGuess(guesses[0]);
        Assert.Equal("other-user", guesses[1].UserId);
        Assert.Equal(guesses[0].Entries, guesses[1].Entries);
        await foreach (var _ in service.GetByConcertIdAsync("missing"))
            Assert.Fail("An unknown concert should not return guesses.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetByConcertId_PropagatesCancellation(bool useMethodToken)
    {
        _repository.GetByConcertIdAsync("concert").Returns(StreamGuesses(SavedGuess()));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var stream = CreateService().GetByConcertIdAsync("concert",
            useMethodToken ? cancellation.Token : CancellationToken.None);
        await using var enumerator = stream.GetAsyncEnumerator(
            useMethodToken ? CancellationToken.None : cancellation.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await enumerator.MoveNextAsync());
    }

    [Fact]
    public async Task Get_RejectsInvalidSavedEntry()
    {
        var guess = SavedGuess();
        guess.Entries.Add(new SetlistGuessEntryDo
        {
            ConcertId = "concert", UserId = "user", Position = 3,
            SongId = 1, SongVariantId = 2
        });
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(guess);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService().GetAsync("concert", "user", CancellationToken.None));
    }

    [Fact]
    public async Task Replace_MapsMultipleEmptyPositionsAndPreservesOrder()
    {
        _concertRepository.GetByPrimaryKeyAsync("concert", Arg.Any<CancellationToken>())
            .Returns(OpenConcert("concert"));
        var saved = SavedGuess();
        saved.Entries =
        [
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 2 },
            new SetlistGuessEntryDo { ConcertId = "concert", UserId = "user", Position = 0 },
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 1, SongId = 1,
                Song = new SongDo { Title = "Song" }
            }
        ];
        _repository.CatalogItemsExistAsync(Arg.Any<IReadOnlyCollection<SetlistGuessEntryDo>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((saved, true));

        var (guess, _) = await CreateService()
            .ReplaceAsync("concert", "user",
            [
                new(SetlistGuessEntryType.Empty, null), new(SetlistGuessEntryType.Song, 1),
                new(SetlistGuessEntryType.Empty, null)
            ], CancellationToken.None);

        Assert.Equal([
            new SetlistGuessEntryBo(SetlistGuessEntryType.Empty, null, null, null),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 1, "Song", null),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Empty, null, null, null)
        ], guess.Entries);
        await _repository.Received(1).ReplaceAsync("concert", "user",
            Arg.Is<IReadOnlyList<SetlistGuessEntryDo>>(entries => entries.Count == 3 &&
                                                                  entries[0].Position == 0 &&
                                                                  entries[0].SongId == null &&
                                                                  entries[0].SongVariantId == null &&
                                                                  entries[0].SongMashupId == null &&
                                                                  entries[1].Position == 1 && entries[1].SongId == 1 &&
                                                                  entries[2].Position == 2 &&
                                                                  entries[2].SongId == null &&
                                                                  entries[2].SongVariantId == null &&
                                                                  entries[2].SongMashupId == null),
            CancellationToken.None);
    }

    [Fact]
    public async Task Get_MapsSongAndVariantWithoutAlbumOrVariantName()
    {
        var guess = SavedGuess();
        guess.Entries =
        [
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 0,
                SongId = 1, Song = new SongDo { Title = "Song" }
            },
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 1,
                SongVariantId = 2, SongVariant = new SongVariantDo { Song = new SongDo { Title = "Song" } }
            }
        ];
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(guess);

        var result = await CreateService()
            .GetAsync("concert", "user", CancellationToken.None);

        Assert.Equal([
            new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 1, "Song", null),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Variant, 2, "Song", null)
        ], result!.Entries);
    }

    [Fact]
    public async Task Replace_RejectsEmptyDuplicateInvalidAndUnknownItems()
    {
        _concertRepository.GetByPrimaryKeyAsync("c", Arg.Any<CancellationToken>())
            .Returns(OpenConcert("c"));
        var service = CreateService();
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() =>
            service.ReplaceAsync("c", "u", [], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 1), new(SetlistGuessEntryType.Song, 1)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new((SetlistGuessEntryType)999, 1)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 0)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, null)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Empty, 1)], CancellationToken.None));
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() => service.ReplaceAsync("c", "u",
            [new(SetlistGuessEntryType.Song, 999)], CancellationToken.None));
        await _repository.DidNotReceive().ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replace_EmitsActivityAndLogsOutcomeWithoutGuessDetails()
    {
        const string concertId = "tracing-test-concert";
        const string userId = "private-user";
        var activities = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == ActivitySourceProvider.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (Equals(activity.GetTagItem("concertId"), concertId))
                    activities.Enqueue(activity);
            }
        };
        ActivitySource.AddActivityListener(listener);
        _repository.CatalogItemsExistAsync(Arg.Any<IReadOnlyCollection<SetlistGuessEntryDo>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        _repository.ReplaceAsync(Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<SetlistGuessEntryDo>>(), Arg.Any<CancellationToken>())
            .Returns((SavedGuess(), true));
        _concertRepository.GetByPrimaryKeyAsync(concertId, Arg.Any<CancellationToken>())
            .Returns(OpenConcert(concertId));
        var logger = new RecordingLogger();
        var service = new SetlistGuessService(_repository, _setlistRepository, _concertRepository, CreateScoreCalculator(), logger);

        await service.ReplaceAsync(concertId, userId, [new(SetlistGuessEntryType.Song, 1)], CancellationToken.None);
        await Assert.ThrowsAsync<InvalidSetlistGuessException>(() =>
            service.ReplaceAsync(concertId, userId, [], CancellationToken.None));

        Assert.Contains(activities, activity => activity.OperationName == nameof(SetlistGuessService.ReplaceAsync)
                                                && Equals(activity.GetTagItem("entryCount"), 1));
        Assert.Contains(logger.Entries, entry => entry.EventId.Id == 12001 && entry.Message.Contains(concertId));
        Assert.Contains(logger.Entries, entry => entry.EventId.Id == 12002 && entry.Message.Contains("No entries"));
        Assert.All(logger.Entries, entry => Assert.DoesNotContain(userId, entry.Message));
        Assert.All(activities,
            activity => Assert.DoesNotContain(activity.TagObjects, tag => Equals(tag.Value, userId)));
    }

    private sealed class RecordingLogger : ILogger<SetlistGuessService>
    {
        public List<(EventId EventId, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((eventId, formatter(state, exception)));
    }

    [Fact]
    public async Task CalculateScore_ReusesAlreadyLoadedEvaluationSetlistAcrossGuesses()
    {
        var service = new SetlistGuessService(_repository, _setlistRepository, _concertRepository, CreateScoreCalculator(),
            NullLogger<SetlistGuessService>.Instance);
        _setlistRepository.GetByPrimaryKeyAsync(12, CancellationToken.None).Returns(new SetlistDo
        {
            Id = 12,
            ConcertId = "concert",
            ConcertTitle = "Concert",
            ConcertType = "Concert",
            ConcertDate = DateTime.UtcNow,
            Entries = []
        });
        var evaluationSetlist = await service.GetSetlistForScoringAsync(12, CancellationToken.None);
        Assert.NotNull(evaluationSetlist);
        var firstGuess = new SetlistGuessBo { ConcertId = "concert", UserId = "first", Entries = [] };
        var secondGuess = new SetlistGuessBo { ConcertId = "concert", UserId = "second", Entries = [] };

        var firstScore = service.CalculateScore(firstGuess, evaluationSetlist!);
        var secondScore = service.CalculateScore(secondGuess, evaluationSetlist);

        Assert.Equal(0, firstScore.TotalPoints);
        Assert.Equal(0, secondScore.TotalPoints);
        await _setlistRepository.Received(1).GetByPrimaryKeyAsync(12, CancellationToken.None);
    }

    [Fact]
    public async Task GetScoreAsync_LoadsTheDesignatedSetlistAndCalculatesScore()
    {
        _repository.GetEvaluationSetlistAsync("concert", CancellationToken.None).Returns(12u);
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(SavedGuess());
        _setlistRepository.GetByPrimaryKeyAsync(12, CancellationToken.None).Returns(new SetlistDo
        {
            Id = 12,
            ConcertId = "concert",
            ConcertTitle = "Concert",
            ConcertType = "Concert",
            ConcertDate = DateTime.UtcNow,
            Entries = []
        });

        var score = await CreateService().GetScoreAsync("concert", "user", CancellationToken.None);

        Assert.Equal(0, score.TotalPoints);
        await _setlistRepository.Received(1).GetByPrimaryKeyAsync(12, CancellationToken.None);
    }

    [Fact]
    public async Task GetScoreAsync_ThrowsWhenNoEvaluationSetlistIsDesignated()
    {
        _repository.GetEvaluationSetlistAsync("concert", CancellationToken.None).Returns((uint?)null);

        await Assert.ThrowsAsync<EvaluationSetlistNotFoundException>(() =>
            CreateService().GetScoreAsync("concert", "user", CancellationToken.None));
    }

    [Fact]
    public async Task GetScoreAsync_ThrowsWhenUserHasNoGuess()
    {
        _repository.GetEvaluationSetlistAsync("concert", CancellationToken.None).Returns(12u);

        await Assert.ThrowsAsync<SetlistGuessNotFoundException>(() =>
            CreateService().GetScoreAsync("concert", "user", CancellationToken.None));
        await _setlistRepository.DidNotReceive().GetByPrimaryKeyAsync(Arg.Any<uint>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetScoreAsync_ThrowsWhenDesignatedSetlistNoLongerExists()
    {
        _repository.GetEvaluationSetlistAsync("concert", CancellationToken.None).Returns(12u);
        _repository.GetAsync("concert", "user", CancellationToken.None).Returns(SavedGuess());

        var exception = await Assert.ThrowsAsync<SetlistNotFoundException>(() =>
            CreateService().GetScoreAsync("concert", "user", CancellationToken.None));

        Assert.Equal(12u, exception.SetlistId);
    }

    private SetlistGuessService CreateService() => new(_repository, _setlistRepository, _concertRepository, CreateScoreCalculator(),
        NullLogger<SetlistGuessService>.Instance);

    private static ScoreCalculator CreateScoreCalculator() =>
        new([], [], NullLogger<ScoreCalculator>.Instance);

    private static ConcertDo OpenConcert(string concertId) => new()
    {
        Id = concertId,
        PostedStartTime = DateTime.UtcNow.AddDays(1),
        Venue = new VenueDo { CountryCode = "US", CurrentName = "Venue", TimeZone = "UTC" }
    };

    private static async IAsyncEnumerable<SetlistGuessDo> StreamGuesses(
        SetlistGuessDo[] guesses, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        foreach (var guess in guesses)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return guess;
        }
    }

    private static IAsyncEnumerable<SetlistGuessDo> StreamGuesses(params SetlistGuessDo[] guesses) =>
        StreamGuesses(guesses, CancellationToken.None);

    private static SetlistGuessDo SavedGuess() => new()
    {
        ConcertId = "concert",
        UserId = "user",
        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        UpdatedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
        Entries =
        [
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 2, SongMashupId = 3,
                SongMashup = new SongMashupDo { Id = 3, Title = "Mashup" }
            },
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 0, SongId = 1,
                Song = new SongDo { Id = 1, Title = "Song", Album = new AlbumDo { Title = "Album" } }
            },
            new SetlistGuessEntryDo
            {
                ConcertId = "concert", UserId = "user", Position = 1, SongVariantId = 2,
                SongVariant = new SongVariantDo
                {
                    Id = 2, VariantName = "Acoustic",
                    Song = new SongDo { Title = "Song", Album = new AlbumDo { Title = "Album" } }
                }
            }
        ]
    };

    private static void AssertSavedGuess(SetlistGuessBo guess)
    {
        Assert.Equal("concert", guess.ConcertId);
        Assert.Equal("user", guess.UserId);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), guess.CreatedAt);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), guess.UpdatedAt);
        Assert.Equal([
            new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 1, "Song", "Album"),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Variant, 2, "Song (Acoustic)", "Album"),
            new SetlistGuessEntryBo(SetlistGuessEntryType.Mashup, 3, "Mashup", null)
        ], guess.Entries);
    }
}