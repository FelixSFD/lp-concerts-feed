using Common.Utils.Diagnostics;
using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

public abstract class ScoringRuleBase
{
    /// <summary>
    /// The unique identifier for this rule. This is used to identify the rule in the scoring results.
    /// </summary>
    public abstract string Id { get; }
    
    /// <summary>
    /// If the rule is satisfied, how many points should be awarded?
    /// </summary>
    protected abstract int PointsOnSuccess { get; }

    /// <summary>
    /// If the rule is not satisfied, how many points should be awarded?
    /// It is possible for a rule to award negative points on failure, if desired.
    /// </summary>
    protected abstract int PointsOnFailure { get; }
    
    /// <summary>
    /// Calculates the points to award based on whether the rule was successful or not.
    /// </summary>
    /// <param name="isSuccessful"></param>
    /// <returns></returns>
    protected virtual int CalculatePoints(bool isSuccessful) => isSuccessful ? PointsOnSuccess : PointsOnFailure;
}


public abstract class SetlistScoringRuleBase : ScoringRuleBase, ISetlistRule
{
    protected abstract bool DoesMatch(SetlistEvaluationContext context);
    
    public RuleResult<SetlistGuessBo> Evaluate(SetlistEvaluationContext context)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("setlists.game.rule.id", Id);
        activity?.SetTag("concertId", context.PredictionSetlist.ConcertId);
        
        var success = DoesMatch(context);
        return new RuleResult<SetlistGuessBo>(
            ScoredItem: context.PredictionSetlist,
            Points: CalculatePoints(success),
            RuleId: Id,
            IsSuccessful: success
        );
    }
}


public abstract class EntryScoringRuleBase : ScoringRuleBase, IEntryRule
{
    protected abstract bool DoesMatch(EntryEvaluationContext context);
    
    
    public RuleResult<SetlistGuessEntryBo> Evaluate(EntryEvaluationContext context)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("setlists.game.rule.id", Id);
        activity?.SetTag("concertId", context.PredictionSetlist.ConcertId);
        
        var success = DoesMatch(context);
        return new RuleResult<SetlistGuessEntryBo>(
            ScoredItem: context.PredictionEntry,
            Points: CalculatePoints(success),
            RuleId: Id,
            IsSuccessful: success
        );
    }
}