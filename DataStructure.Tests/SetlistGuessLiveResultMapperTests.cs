using System.Text.Json;
using System.Text.Json.Serialization;
using Common.Contracts.Generated.Models;
using LPCalendar.DataStructure.Setlists;
using Service.Setlists.SetlistGuessing.Scoring;
using Xunit;

namespace DataStructure.Tests;

public class SetlistGuessLiveResultMapperTests
{
    [Fact]
    public void GuessToDto_StillMapsEntriesInOrder()
    {
        var guess = new SetlistGuessBo
        {
            ConcertId = "concert",
            UserId = "private-user",
            Entries =
            [
                new(SetlistGuessEntryType.Variant, 2, "Variant", "Album"),
                new(SetlistGuessEntryType.Empty, null, null, null)
            ]
        };

        var result = Server.Api.DtoMapper.ToDto(guess);

        Assert.Collection(result.Entries,
            entry =>
            {
                Assert.Equal(SetlistGuessItemTypeDto.Variant, entry.Type);
                Assert.Equal(2, entry.Id);
                Assert.Equal("Variant", entry.Title);
                Assert.Equal("Album", entry.AlbumTitle);
            },
            entry =>
            {
                Assert.Equal(SetlistGuessItemTypeDto.Empty, entry.Type);
                Assert.Null(entry.Id);
                Assert.Null(entry.Title);
                Assert.Null(entry.AlbumTitle);
            });
    }

    [Fact]
    public void ToDto_MapsOrderedComparisonsAndRuleBreakdowns()
    {
        var guess = new SetlistGuessBo { ConcertId = "concert", UserId = "private-user" };
        var song = new SetlistGuessEntryBo(SetlistGuessEntryType.Song, 1, "Song", "Album");
        var empty = new SetlistGuessEntryBo(SetlistGuessEntryType.Empty, null, null, null);
        var actual = new SetlistEntryBo
        {
            Id = "played-entry",
            Title = "Actual title",
            PlayedSongVariant = new SongVariantBo { Id = 2, SongId = 1, VariantName = "Live" }
        };
        var score = new FinalScoreResult(
            [new RuleResult<SetlistGuessBo>(guess, 2, "song-count", true)],
            [
                new EntryScoreResult(song, actual,
                [
                    new RuleResult<SetlistGuessEntryBo>(song, 5, "exact-position", true),
                    new RuleResult<SetlistGuessEntryBo>(song, -1, "other-rule", false)
                ], 4),
                new EntryScoreResult(empty, null, [new RuleResult<SetlistGuessEntryBo>(empty, 0, "exact-position", false)], 0),
                new EntryScoreResult(null, actual, [], 0)
            ],
            6);

        var result = Server.Api.DtoMapper.ToDto(score);

        Assert.Equal(6, result.TotalPoints);
        var setlistRule = Assert.Single(result.SetlistResults);
        Assert.Equal("song-count", setlistRule.RuleId);
        Assert.Equal(2, setlistRule.Points);
        Assert.True(setlistRule.IsSuccessful);
        Assert.Collection(result.EntryResults,
            row =>
            {
                Assert.Equal(SetlistGuessItemTypeDto.Song, row.PredictionEntry.Type);
                Assert.Equal(1, row.PredictionEntry.Id);
                Assert.Equal("Song", row.PredictionEntry.Title);
                Assert.Equal("Album", row.PredictionEntry.AlbumTitle);
                Assert.Equal("played-entry", row.ActualEntry.Id);
                Assert.Equal("Actual title", row.ActualEntry.Title);
                Assert.Equal(2, row.ActualEntry.PlayedSongVariant.Id);
                Assert.Equal("Live", row.ActualEntry.PlayedSongVariant.VariantName);
                Assert.Equal(4, row.TotalPoints);
                Assert.Collection(row.RuleResults,
                    rule =>
                    {
                        Assert.Equal("exact-position", rule.RuleId);
                        Assert.Equal(5, rule.Points);
                        Assert.True(rule.IsSuccessful);
                    },
                    rule =>
                    {
                        Assert.Equal("other-rule", rule.RuleId);
                        Assert.Equal(-1, rule.Points);
                        Assert.False(rule.IsSuccessful);
                    });
            },
            row =>
            {
                Assert.Equal(SetlistGuessItemTypeDto.Empty, row.PredictionEntry.Type);
                Assert.Null(row.PredictionEntry.Id);
                Assert.Null(row.PredictionEntry.Title);
                Assert.Null(row.ActualEntry);
                Assert.False(Assert.Single(row.RuleResults).IsSuccessful);
                Assert.Equal(0, row.TotalPoints);
            },
            row =>
            {
                Assert.Null(row.PredictionEntry);
                Assert.Equal("played-entry", row.ActualEntry.Id);
                Assert.Empty(row.RuleResults);
                Assert.Equal(0, row.TotalPoints);
            });

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter<SetlistGuessItemTypeDto>(
            JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result, options));
        var rows = json.RootElement.GetProperty("entryResults");
        Assert.Equal("song", rows[0].GetProperty("predictionEntry").GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, rows[1].GetProperty("actualEntry").ValueKind);
        Assert.Equal(JsonValueKind.Null, rows[2].GetProperty("predictionEntry").ValueKind);
        Assert.DoesNotContain("private-user", json.RootElement.GetRawText());
    }

    [Fact]
    public void ToDto_MapsEmptyResults()
    {
        var result = Server.Api.DtoMapper.ToDto(new FinalScoreResult([], [], 0));

        Assert.Empty(result.SetlistResults);
        Assert.Empty(result.EntryResults);
        Assert.Equal(0, result.TotalPoints);
    }
}
