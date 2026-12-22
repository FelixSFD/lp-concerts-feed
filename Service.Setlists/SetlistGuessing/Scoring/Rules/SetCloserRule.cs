namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>
/// Awards points if the last song in the predicted setlist matches the last song in the actual setlist.
/// </summary>
[SetlistGuesserScoringRule]
public sealed class SetCloserRule : SetlistScoringRuleBase
{
    public const string RuleId = "set-closer";
    
    public override string Id => RuleId;
    
    protected override int PointsOnSuccess => 4;

    protected override int PointsOnFailure => 0;

    protected override bool DoesMatch(SetlistEvaluationContext context)
    {
        var predicted = context.PredictionSetlist.Entries.LastOrDefault();
        var actual = context.ActualSetlist.Entries.LastOrDefault();
        return predicted?.Id == (actual?.PlayedSong?.Id ?? actual?.PlayedSongVariant?.Id);
    }
}