using LPCalendar.DataStructure.Setlists;

namespace Service.Setlists.SetlistGuessing.Scoring;

public sealed record SetlistEvaluationContext(
    SetlistGuessBo PredictionSetlist,
    SetlistBo ActualSetlist
);

public sealed record EntryEvaluationContext(
    SetlistGuessEntryBo PredictionEntry,
    SetlistEntryBo ActualEntry,
    SetlistGuessBo PredictionSetlist,
    SetlistBo ActualSetlist
);