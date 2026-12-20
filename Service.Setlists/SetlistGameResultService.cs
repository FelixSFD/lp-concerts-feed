using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using LPCalendar.DataStructure.Setlists;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists;

/// <summary>Reads saved results and explicitly recalculates them when requested.</summary>
public class SetlistGameResultService(ISetlistGameResultRepository results, SetlistGuessService guesses)
{
    /// <summary>Returns the stored result without recalculating it, or null if none exists.</summary>
    public async Task<FinalScoreResult?> GetSavedScoreAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);
        activity?.AddTag("userId", userId);
        
        var result = await results.GetAsync(concertId, userId, cancellationToken);
        if (result is null)
            return null;
        
        var guess = await guesses.GetAsync(concertId, userId, cancellationToken)
                    ?? throw new SetlistGuessNotFoundException(concertId);
        
        var setlistId = await guesses.GetEvaluationSetlistAsync(concertId, cancellationToken)
                        ?? throw new EvaluationSetlistNotFoundException(concertId);
        
        var setlist = await guesses.GetSetlistForScoringAsync(setlistId, cancellationToken)
                      ?? throw new SetlistNotFoundException(setlistId);
        
        return SetlistGameResultMapper.ToScore(result, guess, setlist);
    }

    /// <summary>Calculates and atomically saves a new result for a single user's guess.</summary>
    public async Task<FinalScoreResult> RecalculateAsync(string concertId, string userId,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);
        activity?.AddTag("userId", userId);

        var (score, guess) = await guesses.GetScoreWithGuessAsync(concertId, userId, cancellationToken);
        var prediction = guess.Entries.Select((entry, position) => new SetlistGuessEntryDo
        {
            ConcertId = concertId, UserId = userId, Position = (uint)position,
            SongId = entry.Type == SetlistGuessEntryType.Song ? entry.Id : null,
            SongVariantId = entry.Type == SetlistGuessEntryType.Variant ? entry.Id : null,
            SongMashupId = entry.Type == SetlistGuessEntryType.Mashup ? entry.Id : null
        }).ToArray();
        
        await results.ReplaceAsync(SetlistGameResultMapper.ToDataObject(score, concertId, userId), prediction,
            cancellationToken);
        
        return score;
    }
}