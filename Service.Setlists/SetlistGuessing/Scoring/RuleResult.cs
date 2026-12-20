using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring;

public sealed record RuleResult<TScoredItem>(
    TScoredItem ScoredItem,
    int Points,
    string RuleId,
    bool IsSuccessful
);


public sealed record FinalScoreResult(
    IReadOnlyList<RuleResult<SetlistGuessBo>> SetlistResults,
    IReadOnlyList<RuleResult<SetlistGuessEntryBo>> EntryResults,
    int TotalPoints
);
