using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring;

public sealed record SetlistEvaluationContext(
    SetlistGuessBo PredictionSetlist,
    SetlistBo ActualSetlist
);

/// <summary>Provides the guessed entry and its corresponding actual entry, if one exists.</summary>
public sealed record EntryEvaluationContext(
    SetlistGuessEntryBo PredictionEntry,
    SetlistEntryBo? ActualEntry,
    SetlistGuessBo PredictionSetlist,
    SetlistBo ActualSetlist
);