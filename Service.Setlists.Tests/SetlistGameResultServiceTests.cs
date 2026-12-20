using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists.Tests;

public class SetlistGameResultServiceTests
{
    [Fact]
    public void SavedResult_UsesCurrentGuessAndSetlistAndPreservesPoints()
    {
        var prediction = new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 3, "Original song", "Album");
        var empty = new SetlistGuessEntryBo(SetlistGuessEntryType.Empty, null, null, null);
        var guess = new SetlistGuessBo { ConcertId = "concert", UserId = "user", Entries = [prediction, empty] };
        var actual = new SetlistEntryBo
        {
            Id = "entry", Title = "Original actual", SortNumber = 4, ExtraNotes = "notes",
            PlayedSong = new SongBo { Id = 3, Title = "Original song", Album = new AlbumBo { Id = 7, Title = "Album" } },
            SongExtras = [new SetlistEntrySongExtraBo
            {
                Id = "extra", Type = SetlistEntrySongExtraBo.ExtraType.ExtraVerse, Description = "verse",
                Song = new SongBo { Id = 4, Title = "Guest song" }
            }]
        };
        var score = new FinalScoreResult(
            [new(guess, -2, "count", false), new(guess, 4, "count", true)],
            [new(prediction, actual, [new(prediction, -3, "position", false)], -3),
             new(empty, null, [], 0),
             new(null, new SetlistEntryBo { Id = "other", Title = "Actual only" }, [], 0)], -1);
        var snapshot = SetlistGameResultMapper.ToDataObject(score, "concert", "user");
        guess.Entries[0] = prediction with { Title = "Updated song", AlbumTitle = "Updated album" };
        actual.Title = "Changed after scoring";
        actual.PlayedSong!.Title = "Changed song";
        actual.SongExtras.Clear();
        snapshot.Details = snapshot.Details.Reverse().ToList();
        var setlist = new SetlistBo
        {
            ConcertId = "concert", ConcertTitle = "Concert", Entries =
            [actual, new SetlistEntryBo { Id = "new", Title = "New entry" },
             new SetlistEntryBo { Id = "other", Title = "Actual only" }]
        };

        var restored = SetlistGameResultMapper.ToScore(snapshot, guess, setlist);
        Assert.Equal(-1, restored.TotalPoints);
        Assert.Equal(new[] { -2, 4 }, restored.SetlistResults.Select(r => r.Points));
        Assert.Same(guess, restored.SetlistResults[0].ScoredItem);
        Assert.Equal("Updated song", restored.EntryResults[0].PredictionEntry!.Title);
        Assert.Equal("Updated album", restored.EntryResults[0].PredictionEntry!.AlbumTitle);
        Assert.Same(guess.Entries[0], restored.EntryResults[0].RuleResults[0].ScoredItem);
        Assert.Equal(-3, restored.EntryResults[0].RuleResults[0].Points);
        Assert.Equal("Changed after scoring", restored.EntryResults[0].ActualEntry!.Title);
        Assert.Equal("Changed song", restored.EntryResults[0].ActualEntry!.PlayedSong!.Title);
        Assert.Empty(restored.EntryResults[0].ActualEntry!.SongExtras);
        Assert.Equal(-3, restored.EntryResults[0].TotalPoints);
        Assert.Equal(SetlistGuessEntryType.Empty, restored.EntryResults[1].PredictionEntry!.Type);
        Assert.Equal("New entry", restored.EntryResults[1].ActualEntry!.Title);
        Assert.Null(restored.EntryResults[2].PredictionEntry);
        Assert.Equal("Actual only", restored.EntryResults[2].ActualEntry!.Title);
        setlist.Entries.Clear();
        restored = SetlistGameResultMapper.ToScore(snapshot, guess, setlist);
        Assert.Equal(2, restored.EntryResults.Count);
        Assert.Null(restored.EntryResults[0].ActualEntry);
        Assert.Equal(-3, restored.EntryResults[0].TotalPoints);
    }

    [Fact]
    public async Task Get_LoadsOnlySavedResult_AndReturnsNullWhenMissing()
    {
        var results = Substitute.For<ISetlistGameResultRepository>();
        var guesses = Substitute.For<ISetlistGuessRepository>();
        var setlists = Substitute.For<ISetlistRepository>();
        var service = CreateService(results, guesses, setlists);
        var snapshot = SetlistGameResultMapper.ToDataObject(new FinalScoreResult([], [], 17), "concert", "user");
        results.GetAsync("concert", "user", default).Returns(snapshot);
        guesses.GetAsync("concert", "user", default).Returns(new SetlistGuessDo { ConcertId = "concert", UserId = "user" });
        guesses.GetEvaluationSetlistAsync("concert", default).Returns(12u);
        setlists.GetByPrimaryKeyAsync(12u, default).Returns(new SetlistDo
        {
            Id = 12, ConcertId = "concert", ConcertTitle = "Concert", ConcertType = "Concert",
            ConcertDate = DateTime.UtcNow, Entries = []
        });

        Assert.Equal(17, (await service.GetSavedScoreAsync("concert", "user", default))!.TotalPoints);
        Assert.Null(await service.GetSavedScoreAsync("concert", "missing", default));
        await guesses.Received(1).GetAsync("concert", "user", default);
        await guesses.DidNotReceive().GetAsync("concert", "missing", default);
        await guesses.Received(1).GetEvaluationSetlistAsync("concert", default);
        await setlists.Received(1).GetByPrimaryKeyAsync(12u, default);
        await results.DidNotReceiveWithAnyArgs().ReplaceAsync(default!, default!, default);
    }

    [Fact]
    public async Task Get_WithSavedResult_RequiresCurrentEvaluationSetlist()
    {
        var results = Substitute.For<ISetlistGameResultRepository>();
        var guesses = Substitute.For<ISetlistGuessRepository>();
        var setlists = Substitute.For<ISetlistRepository>();
        results.GetAsync("concert", "user", default).Returns(
            SetlistGameResultMapper.ToDataObject(new FinalScoreResult([], [], 17), "concert", "user"));
        guesses.GetAsync("concert", "user", default).Returns(new SetlistGuessDo { ConcertId = "concert", UserId = "user" });
        var service = CreateService(results, guesses, setlists);

        await Assert.ThrowsAsync<EvaluationSetlistNotFoundException>(() => service.GetSavedScoreAsync("concert", "user", default));
        guesses.GetEvaluationSetlistAsync("concert", default).Returns(12u);
        await Assert.ThrowsAsync<SetlistNotFoundException>(() => service.GetSavedScoreAsync("concert", "user", default));
        await results.DidNotReceiveWithAnyArgs().ReplaceAsync(default!, default!, default);
    }

    [Fact]
    public async Task Recalculate_ExplicitlyComputesAndSavesResult()
    {
        var results = Substitute.For<ISetlistGameResultRepository>();
        var guesses = Substitute.For<ISetlistGuessRepository>();
        var setlists = Substitute.For<ISetlistRepository>();
        guesses.GetEvaluationSetlistAsync("concert", default).Returns(12u);
        guesses.GetAsync("concert", "user", default).Returns(new SetlistGuessDo
        {
            ConcertId = "concert", UserId = "user", Entries = []
        });
        setlists.GetByPrimaryKeyAsync(12u, default).Returns(new SetlistDo
        {
            Id = 12, ConcertId = "concert", ConcertTitle = "Concert", ConcertType = "Concert",
            ConcertDate = DateTime.UtcNow, Entries = []
        });

        var score = await CreateService(results, guesses, setlists).RecalculateAsync("concert", "user", default);

        Assert.Equal(0, score.TotalPoints);
        await results.Received(1).ReplaceAsync(Arg.Is<SetlistGameResultDo>(r =>
            r.ConcertId == "concert" && r.UserId == "user" && r.TotalScore == 0),
            Arg.Is<IReadOnlyList<SetlistGuessEntryDo>>(p => p.Count == 0), default);
    }

    private static SetlistGameResultService CreateService(ISetlistGameResultRepository results,
        ISetlistGuessRepository guesses, ISetlistRepository setlists) => new(results,
        new SetlistGuessService(guesses, setlists, new ScoreCalculator([], [], NullLogger<ScoreCalculator>.Instance),
            NullLogger<SetlistGuessService>.Instance));
}



