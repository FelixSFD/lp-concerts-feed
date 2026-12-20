namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>
/// Awards points if the first song in the predicted setlist matches the first song in the actual setlist.
/// </summary>
[SetlistGuesserScoringRule]
public sealed class SetOpenerRule : SetlistScoringRuleBase
{
    public override string Id => "set-opener";
    
    protected override int PointsOnSuccess => 2;

    protected override int PointsOnFailure => 0;

    protected override bool DoesMatch(SetlistEvaluationContext context)
    {
        var predicted = context.PredictionSetlist.Entries.FirstOrDefault();
        var actual = context.ActualSetlist.Entries.FirstOrDefault();
        return predicted?.Id == (actual?.PlayedSong?.Id ?? actual?.PlayedSongVariant?.Id);
    }
}