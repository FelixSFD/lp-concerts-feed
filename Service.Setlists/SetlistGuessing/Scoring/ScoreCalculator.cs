using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Service.Setlists.SetlistGuessing.Scoring.Rules;

namespace Service.Setlists.SetlistGuessing.Scoring;

/// <summary>Evaluates a setlist guess against the actual setlist.</summary>
public class ScoreCalculator(
    IEnumerable<ISetlistRule> setlistRules,
    IEnumerable<IEntryRule> entryRules,
    ILogger<ScoreCalculator> logger)
{
    /// <summary>Calculates rule scores and compares both setlists in their given order.</summary>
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
        
        var entryResults = new List<EntryScoreResult>();
        var count = Math.Max(prediction.Entries.Count, actualSetlist.Entries.Count);
        for (var i = 0; i < count; i++)
        {
            var actualEntry = i < actualSetlist.Entries.Count ? actualSetlist.Entries[i] : null;
            var predictionEntry = i < prediction.Entries.Count ? prediction.Entries[i] : null;
            var ruleResults = new List<RuleResult<SetlistGuessEntryBo>>();

            if (predictionEntry is not null)
            {
                var entryContext = new EntryEvaluationContext(
                    PredictionEntry: predictionEntry,
                    ActualEntry: actualEntry,
                    PredictionSetlist: prediction,
                    ActualSetlist: actualSetlist);

                foreach (var entryRule in entryRules)
                    ruleResults.Add(entryRule.Evaluate(entryContext));
            }

            entryResults.Add(new EntryScoreResult(
                predictionEntry, actualEntry, ruleResults, ruleResults.Sum(r => r.Points)));
        }

        var finalResult = new FinalScoreResult(
            SetlistResults: headerResults,
            EntryResults: entryResults,
            TotalPoints: headerResults.Sum(r => r.Points) + entryResults.Sum(r => r.TotalPoints)
        );
        Log.SetlistGuessScored(logger, prediction.ConcertId, prediction.Entries.Count,
            actualSetlist.Entries.Count, finalResult.TotalPoints);
        return finalResult;
    }
}