using Database.Setlists.DataObjects;
using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring;

/// <summary>Maps score results to saved rule outcomes.</summary>
public static class SetlistGameResultMapper
{
    /// <summary>Stores the total and the individual rule outcomes.</summary>
    public static SetlistGameResultDo ToDataObject(FinalScoreResult score, string concertId, string userId)
    {
        var id = Guid.NewGuid().ToString();
        var now = DateTimeOffset.UtcNow;
        var result = new SetlistGameResultDo
        {
            Id = id, ConcertId = concertId, UserId = userId, TotalScore = score.TotalPoints, CreatedAt = now
        };
        for (var i = 0; i < score.SetlistResults.Count; i++)
            result.Details.Add(ToDetail(score.SetlistResults[i], id, -1, i, now));
        for (var i = 0; i < score.EntryResults.Count; i++)
        {
            var entry = score.EntryResults[i];
            for (var j = 0; j < entry.RuleResults.Count; j++)
                result.Details.Add(ToDetail(entry.RuleResults[j], id, i, j, now));
        }
        return result;
    }

    /// <summary>Restores saved scores with the current guess and evaluation setlist.</summary>
    public static FinalScoreResult ToScore(SetlistGameResultDo result, SetlistGuessBo guess, SetlistBo actualSetlist)
    {
        if (result.ConcertId != guess.ConcertId || result.UserId != guess.UserId ||
            result.Details.Any(d => d.EntryPosition < -1 || d.EntryPosition >= guess.Entries.Count))
            throw new InvalidOperationException("The saved result does not match its guess.");
        var setlistResults = result.Details.Where(d => d.EntryPosition == -1).OrderBy(d => d.Position)
            .Select(detail => ToRuleResult(detail, guess)).ToArray();
        var count = Math.Max(guess.Entries.Count, actualSetlist.Entries.Count);
        var entryResults = Enumerable.Range(0, count).Select(position =>
        {
            var prediction = position < guess.Entries.Count ? guess.Entries[position] : null;
            var details = result.Details.Where(d => d.EntryPosition == position).OrderBy(d => d.Position).ToArray();
            return new EntryScoreResult(prediction,
                position < actualSetlist.Entries.Count ? actualSetlist.Entries[position] : null,
                details.Select(detail => ToRuleResult(detail, prediction!)).ToArray(), details.Sum(d => d.Score));
        }).ToArray();
        return new FinalScoreResult(setlistResults, entryResults, result.TotalScore);
    }

    private static SetlistGameResultDetailDo ToDetail<T>(RuleResult<T> rule, string id, int entryPosition,
        int position, DateTimeOffset now) => new()
    {
        ResultId = id, EntryPosition = entryPosition, Position = position, RuleId = rule.RuleId,
        WasSuccessful = rule.IsSuccessful, Score = rule.Points, CreatedAt = now
    };

    private static RuleResult<T> ToRuleResult<T>(SetlistGameResultDetailDo detail, T scoredItem) =>
        new(scoredItem, detail.Score, detail.RuleId, detail.WasSuccessful);

}


