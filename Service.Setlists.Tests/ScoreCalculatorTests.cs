using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Service.Setlists.SetlistGuessing.Scoring;
using Service.Setlists.SetlistGuessing.Scoring.Rules;

namespace Service.Setlists.Tests;

public class ScoreCalculatorTests
{
    [Theory]
    [InlineData(SetlistGuessEntryType.Song)]
    [InlineData(SetlistGuessEntryType.Variant)]
    [InlineData(SetlistGuessEntryType.Mashup)]
    public void ExactPosition_MatchesOnlySameTypeAndId(SetlistGuessEntryType type)
    {
        var prediction = GuessEntry(type, 1);
        var rule = new ExactPositionRule();

        var match = rule.Evaluate(Context(prediction, ActualEntry(type, 1)));
        var wrongId = rule.Evaluate(Context(prediction, ActualEntry(type, 2)));
        var otherType = type == SetlistGuessEntryType.Song
            ? SetlistGuessEntryType.Variant
            : SetlistGuessEntryType.Song;
        var wrongType = rule.Evaluate(Context(prediction, ActualEntry(otherType, 1)));

        Assert.True(match.IsSuccessful);
        Assert.Equal(5, match.Points);
        Assert.Equal("exact-position", match.RuleId);
        Assert.Same(prediction, match.ScoredItem);
        Assert.False(wrongId.IsSuccessful);
        Assert.Equal(0, wrongId.Points);
        Assert.False(wrongType.IsSuccessful);
        Assert.Equal(0, wrongType.Points);
    }

    [Fact]
    public void ExactPosition_DoesNotMatchEmptyMissingOrUnidentifiedEntries()
    {
        var rule = new ExactPositionRule();
        var noCatalogEntry = new SetlistEntryBo { Id = "entry", Title = "Unknown" };

        Assert.False(rule.Evaluate(Context(GuessEntry(SetlistGuessEntryType.Empty, null), noCatalogEntry)).IsSuccessful);
        Assert.False(rule.Evaluate(Context(GuessEntry(SetlistGuessEntryType.Song, null), noCatalogEntry)).IsSuccessful);
        Assert.False(rule.Evaluate(Context(GuessEntry(SetlistGuessEntryType.Song, 0), ActualEntry(SetlistGuessEntryType.Song, 0))).IsSuccessful);
        Assert.False(rule.Evaluate(Context(GuessEntry(SetlistGuessEntryType.Song, 1), null)).IsSuccessful);
    }

    [Fact]
    public void CalculateScore_ComparesPositionsAndIncludesRuleBreakdown()
    {
        var prediction = Guess(GuessEntry(SetlistGuessEntryType.Song, 1),
            GuessEntry(SetlistGuessEntryType.Song, 2));
        var actual = Setlist(ActualEntry(SetlistGuessEntryType.Song, 1),
            ActualEntry(SetlistGuessEntryType.Song, 3));
        var logger = new RecordingLogger();
        var calculator = new ScoreCalculator([new SongCountRule()], [new ExactPositionRule()], logger);

        var result = calculator.CalculateScore(prediction, actual);

        Assert.Equal(7, result.TotalPoints);
        var setlistRule = Assert.Single(result.SetlistResults);
        Assert.Equal("song-count", setlistRule.RuleId);
        Assert.True(setlistRule.IsSuccessful);
        Assert.Equal(2, setlistRule.Points);
        Assert.Collection(result.EntryResults,
            row =>
            {
                Assert.Same(prediction.Entries[0], row.PredictionEntry);
                Assert.Same(actual.Entries[0], row.ActualEntry);
                Assert.Equal(5, row.TotalPoints);
                Assert.True(Assert.Single(row.RuleResults).IsSuccessful);
            },
            row =>
            {
                Assert.Same(prediction.Entries[1], row.PredictionEntry);
                Assert.Same(actual.Entries[1], row.ActualEntry);
                Assert.Equal(0, row.TotalPoints);
                Assert.False(Assert.Single(row.RuleResults).IsSuccessful);
            });
        Assert.Contains(logger.Entries, entry => entry.EventId.Id == 12007 &&
            entry.Message.Contains("concert") && !entry.Message.Contains("private-user"));
    }

    [Fact]
    public void CalculateScore_ExtraGuessesProduceFailedRuleResults()
    {
        var prediction = Guess(GuessEntry(SetlistGuessEntryType.Song, 1),
            GuessEntry(SetlistGuessEntryType.Song, 2));
        var result = Calculator().CalculateScore(prediction, Setlist(ActualEntry(SetlistGuessEntryType.Song, 1)));

        Assert.Equal(5, result.TotalPoints);
        Assert.False(Assert.Single(result.SetlistResults).IsSuccessful);
        Assert.Equal(2, result.EntryResults.Count);
        var extra = result.EntryResults[1];
        Assert.Same(prediction.Entries[1], extra.PredictionEntry);
        Assert.Null(extra.ActualEntry);
        Assert.Equal(0, extra.TotalPoints);
        Assert.False(Assert.Single(extra.RuleResults).IsSuccessful);
    }

    [Fact]
    public void CalculateScore_ExtraActualEntriesAppearWithoutRuleResults()
    {
        var actual = Setlist(ActualEntry(SetlistGuessEntryType.Song, 1),
            ActualEntry(SetlistGuessEntryType.Song, 2));
        var rule = Substitute.For<IEntryRule>();
        rule.Evaluate(Arg.Any<EntryEvaluationContext>())
            .Returns(call => new RuleResult<SetlistGuessEntryBo>(
                call.Arg<EntryEvaluationContext>().PredictionEntry, 5, "test", true));
        var calculator = new ScoreCalculator([new SongCountRule()], [rule], NullLogger<ScoreCalculator>.Instance);

        var result = calculator.CalculateScore(Guess(GuessEntry(SetlistGuessEntryType.Song, 1)), actual);

        Assert.Equal(5, result.TotalPoints);
        Assert.False(Assert.Single(result.SetlistResults).IsSuccessful);
        Assert.Equal(2, result.EntryResults.Count);
        var extra = result.EntryResults[1];
        Assert.Null(extra.PredictionEntry);
        Assert.Same(actual.Entries[1], extra.ActualEntry);
        Assert.Equal(0, extra.TotalPoints);
        Assert.Empty(extra.RuleResults);
        rule.Received(1).Evaluate(Arg.Any<EntryEvaluationContext>());
    }

    [Fact]
    public void CalculateScore_ItemsAtDifferentPositionsDoNotMatch()
    {
        var result = Calculator().CalculateScore(
            Guess(GuessEntry(SetlistGuessEntryType.Song, 1), GuessEntry(SetlistGuessEntryType.Song, 2)),
            Setlist(ActualEntry(SetlistGuessEntryType.Song, 2), ActualEntry(SetlistGuessEntryType.Song, 1)));

        Assert.Equal(2, result.TotalPoints);
        Assert.All(result.EntryResults, row =>
        {
            Assert.Equal(0, row.TotalPoints);
            Assert.False(Assert.Single(row.RuleResults).IsSuccessful);
        });
    }

    [Fact]
    public void CalculateScore_OneEmptyListStillProducesComparisonRows()
    {
        var prediction = Guess(GuessEntry(SetlistGuessEntryType.Song, 1));
        var actual = Setlist(ActualEntry(SetlistGuessEntryType.Song, 1));

        var missingActual = Calculator().CalculateScore(prediction, Setlist());
        var missingGuess = Calculator().CalculateScore(Guess(), actual);

        var guessOnly = Assert.Single(missingActual.EntryResults);
        Assert.Same(prediction.Entries[0], guessOnly.PredictionEntry);
        Assert.Null(guessOnly.ActualEntry);
        Assert.False(Assert.Single(guessOnly.RuleResults).IsSuccessful);
        Assert.Equal(0, missingActual.TotalPoints);

        var actualOnly = Assert.Single(missingGuess.EntryResults);
        Assert.Null(actualOnly.PredictionEntry);
        Assert.Same(actual.Entries[0], actualOnly.ActualEntry);
        Assert.Empty(actualOnly.RuleResults);
        Assert.Equal(0, missingGuess.TotalPoints);
    }

    [Fact]
    public void CalculateScore_EmptyListsAndMultipleRulesAggregateCorrectly()
    {
        var empty = Calculator().CalculateScore(Guess(), Setlist());
        Assert.Empty(empty.EntryResults);
        Assert.Equal(2, empty.TotalPoints);

        var extraRule = Substitute.For<IEntryRule>();
        extraRule.Evaluate(Arg.Any<EntryEvaluationContext>())
            .Returns(call => new RuleResult<SetlistGuessEntryBo>(
                call.Arg<EntryEvaluationContext>().PredictionEntry, 3, "extra", true));
        var calculator = new ScoreCalculator([new SongCountRule()], [new ExactPositionRule(), extraRule],
            NullLogger<ScoreCalculator>.Instance);

        var result = calculator.CalculateScore(Guess(GuessEntry(SetlistGuessEntryType.Song, 1)),
            Setlist(ActualEntry(SetlistGuessEntryType.Song, 1)));

        var row = Assert.Single(result.EntryResults);
        Assert.Equal(8, row.TotalPoints);
        Assert.Equal(["exact-position", "extra"], row.RuleResults.Select(r => r.RuleId));
        Assert.Equal(10, result.TotalPoints);
    }

    private static ScoreCalculator Calculator() =>
        new([new SongCountRule()], [new ExactPositionRule()], NullLogger<ScoreCalculator>.Instance);

    private static SetlistGuessEntryBo GuessEntry(SetlistGuessEntryType type, uint? id) =>
        new(type, id, "Guess", null);

    private static SetlistGuessBo Guess(params SetlistGuessEntryBo[] entries) =>
        new() { ConcertId = "concert", UserId = "private-user", Entries = [.. entries] };

    private static SetlistBo Setlist(params SetlistEntryBo[] entries) =>
        new() { ConcertId = "concert", ConcertTitle = "Concert", Entries = [.. entries] };

    private static EntryEvaluationContext Context(SetlistGuessEntryBo prediction, SetlistEntryBo? actual) =>
        new(prediction, actual, Guess(prediction), Setlist());

    private static SetlistEntryBo ActualEntry(SetlistGuessEntryType type, uint id) =>
        new()
        {
            Id = "entry",
            Title = "Actual",
            PlayedSong = type == SetlistGuessEntryType.Song ? new SongBo { Id = id } : null,
            PlayedSongVariant = type == SetlistGuessEntryType.Variant ? new SongVariantBo { Id = id } : null,
            PlayedSongMashup = type == SetlistGuessEntryType.Mashup
                ? new SongMashupBo { Id = id, Title = "Mashup", Songs = [] }
                : null
        };

    private sealed class RecordingLogger : ILogger<ScoreCalculator>
    {
        public List<(EventId EventId, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((eventId, formatter(state, exception)));
    }
}
