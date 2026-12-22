using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>Awards points when the exact catalog item was played at the guessed position.</summary>
[SetlistGuesserScoringRule]
public sealed class ExactPositionRule : EntryScoringRuleBase
{
    public const string RuleId = "exact-position";
    
    /// <inheritdoc />
    public override string Id => RuleId;

    /// <inheritdoc />
    protected override int PointsOnSuccess => 5;

    /// <inheritdoc />
    protected override int PointsOnFailure => 0;

    /// <inheritdoc />
    protected override bool DoesMatch(EntryEvaluationContext context)
    {
        if (context.PredictionEntry.Id is not > 0 || context.ActualEntry is null)
            return false;

        return context.PredictionEntry.Type switch
        {
            SetlistGuessEntryType.Song => context.ActualEntry.PlayedSong?.Id == context.PredictionEntry.Id,
            SetlistGuessEntryType.Variant => context.ActualEntry.PlayedSongVariant?.Id == context.PredictionEntry.Id,
            SetlistGuessEntryType.Mashup => context.ActualEntry.PlayedSongMashup?.Id == context.PredictionEntry.Id,
            _ => false
        };
    }
}
