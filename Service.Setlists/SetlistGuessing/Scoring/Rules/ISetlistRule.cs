using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring.Rules;

/// <summary>
/// A scoring rule that applies to an entire setlist guess, rather than a single entry.
/// </summary>
public interface ISetlistRule
{
    string Id { get; }

    RuleResult<SetlistGuessBo> Evaluate(SetlistEvaluationContext context);
}

/// <summary>
/// A scoring rule that applies to a single entry in a setlist guess, rather than the entire setlist.
/// </summary>
public interface IEntryRule
{
    string Id { get; }

    RuleResult<SetlistGuessEntryBo> Evaluate(EntryEvaluationContext context);
}