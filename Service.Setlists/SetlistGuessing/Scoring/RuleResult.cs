using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring;

/// <summary>The outcome of applying a scoring rule to an item.</summary>
public sealed record RuleResult<TScoredItem>(
    TScoredItem ScoredItem,
    int Points,
    string RuleId,
    bool IsSuccessful
);

/// <summary>A comparison of the guessed and actual entries at one position.</summary>
public sealed record EntryScoreResult(
    SetlistGuessEntryBo? PredictionEntry,
    SetlistEntryBo? ActualEntry,
    IReadOnlyList<RuleResult<SetlistGuessEntryBo>> RuleResults,
    int TotalPoints
);

/// <summary>The setlist-level scores and ordered entry comparisons for a guess.</summary>
public sealed record FinalScoreResult(
    IReadOnlyList<RuleResult<SetlistGuessBo>> SetlistResults,
    IReadOnlyList<EntryScoreResult> EntryResults,
    int TotalPoints
);
