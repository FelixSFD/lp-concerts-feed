using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>Awards points when the predicted song count matches the actual count.</summary>
[SetlistGuesserScoringRule]
public sealed class CorrectSongAtAnyPositionRule : EntryScoringRuleBase
{
    public const string RuleId = "correct-song-at-any-position";
    
    private const int PointsPerCorrectSong = 1;
    private const int PenaltyForIncorrectSong = -3;
    
    public override string Id => RuleId;

    protected override int PointsOnSuccess => PointsPerCorrectSong;

    protected override int PointsOnFailure => PenaltyForIncorrectSong;
    
    /// <inheritdoc />
    protected override bool DoesMatch(EntryEvaluationContext context)
    {
        var songPlayed = context
            .ActualSetlist
            .Entries
            .Any(actualEntry => EntryMatches(actualEntry, context.PredictionEntry));
        return songPlayed;
    }
    
    private static bool EntryMatches(SetlistEntryBo actualEntry, SetlistGuessEntryBo predictionEntry)
    {
        return predictionEntry.Type switch
        {
            SetlistGuessEntryType.Song => predictionEntry.Type == SetlistGuessEntryType.Song &&
                                          predictionEntry.Id == actualEntry.PlayedSong?.Id,
            SetlistGuessEntryType.Variant => predictionEntry.Type == SetlistGuessEntryType.Variant &&
                                             predictionEntry.Id == actualEntry.PlayedSongVariant?.Id,
            SetlistGuessEntryType.Mashup => predictionEntry.Type == SetlistGuessEntryType.Mashup &&
                                            predictionEntry.Id == actualEntry.PlayedSongMashup?.Id,
            _ => false
        };
    }
}