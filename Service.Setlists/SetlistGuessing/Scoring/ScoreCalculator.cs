using LPCalendar.DataStructure.Setlists;
using Service.Setlists.SetlistGuessing.Scoring.Rules;

namespace Service.Setlists.SetlistGuessing.Scoring;

public class ScoreCalculator(
    IEnumerable<ISetlistRule> setlistRules,
    IEnumerable<IEntryRule> entryRules)
{
    public FinalScoreResult CalculateScore(
        SetlistGuessBo prediction,
        SetlistBo actualSetlist)
    {
        var setlistContext = new SetlistEvaluationContext(
            prediction,
            actualSetlist);

        var headerResults = new List<RuleResult<SetlistGuessBo>>();
        foreach (var setlistRule in setlistRules)
        {
            var result = setlistRule.Evaluate(setlistContext);
            headerResults.Add(result);
        }
        
        var entryResults = new List<RuleResult<SetlistGuessEntryBo>>();
        for (var i = 0; i < prediction.Entries.Count; i++)
        {
            var actualEntry = actualSetlist.Entries[i];
            var predictionEntry = prediction.Entries[i];
            
            var entryContext = new EntryEvaluationContext(
                PredictionEntry: predictionEntry,
                ActualEntry: actualEntry,
                PredictionSetlist: prediction,
                ActualSetlist: actualSetlist);
            
            foreach (var entryRule in entryRules)
            {
                var result = entryRule.Evaluate(entryContext);
                entryResults.Add(result);
            }
        }

        return new FinalScoreResult(
            SetlistResults: headerResults,
            EntryResults: entryResults,
            TotalPoints: headerResults.Sum(r => r.Points) + entryResults.Sum(r => r.Points)
        );
    }
}