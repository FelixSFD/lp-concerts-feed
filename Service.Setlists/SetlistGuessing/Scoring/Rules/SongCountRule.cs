namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>Awards points when the predicted song count matches the actual count.</summary>
[SetlistGuesserScoringRule]
public sealed class SongCountRule : SetlistScoringRuleBase
{
    public const string RuleId = "song-count";
    
    public override string Id => RuleId;
    
    protected override int PointsOnSuccess => 2;

    protected override int PointsOnFailure => 0;

    protected override bool DoesMatch(SetlistEvaluationContext context)
    {
        var predicted = context.PredictionSetlist.Entries.Count;
        var actual = context.ActualSetlist.Entries.Count;
        return predicted == actual;
    }
}
