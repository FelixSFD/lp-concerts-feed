using Common.Utils;
using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Database.Tours.Filters;
using Database.Tours.Repositories;
using LPCalendar.DataStructure.Setlists;
using Microsoft.AspNetCore.OutputCaching;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists;

/// <summary>Reads saved results and explicitly recalculates them when requested.</summary>
public class SetlistGameResultService(ISetlistGameResultRepository results, IConcertRepository concertRepository, IOutputCacheStore outputCacheStore, SetlistGuessService guesses)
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
    
    /// <summary>
    /// Returns the leaderboard for a specific concert based on the stored results. New results will not be calculated; use RecalculateAsync to update a user's result.
    /// </summary>
    /// <param name="concertId">The ID of the concert.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>An asynchronous stream of leaderboard entries.</returns>
    public IAsyncEnumerable<ConcertLeaderboardEntry> GetLeaderboardForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);

        return results.GetConcertResultsAsync(concertId, cancellationToken)
            .Select(DtoMapper.ToLeaderboardEntry);
    }
    
    public IAsyncEnumerable<ConcertLeaderboardEntry> GetLeaderboardForTourAsync(string tourId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("tourId", tourId);
        
        var concertByTourFilter = new ConcertFilter
        {
            TourId = tourId,
        };
        
        var concerts = concertRepository
            .GetConcerts(cancellationToken, concertByTourFilter);

        return results.GetConcertResultsAsync(concerts.Select(c => c.Id), cancellationToken)
            .Select(DtoMapper.ToLeaderboardEntry);
    }

    /// <summary>Calculates and atomically saves a new result for a single user's guess.</summary>
    public async Task<FinalScoreResult> RecalculateAsync(string concertId, string userId,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);
        activity?.AddTag("userId", userId);

        var (score, guess) = await guesses.GetScoreWithGuessAsync(concertId, userId, cancellationToken);
        await SaveScoreAsync(concertId, guess, score, cancellationToken);
        return score;
    }

    /// <summary>Saves each guess's score, replacing any existing result for that user.</summary>
    /// <remarks>Each result is saved atomically; earlier saves remain if a later save fails.</remarks>
    public async Task SaveMultipleAsync(string concertId, IReadOnlyList<(SetlistGuessBo Guess, FinalScoreResult Score)> scores,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);

        cancellationToken.ThrowIfCancellationRequested();
        if (scores.Any(item => item.Guess.ConcertId != concertId))
            throw new ArgumentException("All guesses must belong to the specified concert.", nameof(scores));

        foreach (var (guess, score) in scores)
            await SaveScoreAsync(concertId, guess, score, false, cancellationToken);
        
        // clear the cache after all results have been saved
        await InvalidateCacheForConcertResultsAsync(concertId, cancellationToken);
    }

    private async Task SaveScoreAsync(string concertId, SetlistGuessBo guess, FinalScoreResult score,
        CancellationToken cancellationToken)
    {
        await SaveScoreAsync(concertId, guess, score, true, cancellationToken);
    }
    
    private async Task SaveScoreAsync(string concertId, SetlistGuessBo guess, FinalScoreResult score,
        bool invalidateCache,
        CancellationToken cancellationToken)
    {
        var prediction = guess.Entries.Select((entry, position) => new SetlistGuessEntryDo
        {
            ConcertId = concertId, UserId = guess.UserId, Position = (uint)position,
            SongId = entry.Type == SetlistGuessEntryType.Song ? entry.Id : null,
            SongVariantId = entry.Type == SetlistGuessEntryType.Variant ? entry.Id : null,
            SongMashupId = entry.Type == SetlistGuessEntryType.Mashup ? entry.Id : null
        }).ToArray();
        
        await results.ReplaceAsync(SetlistGameResultMapper.ToDataObject(score, concertId, guess.UserId), prediction,
            cancellationToken);

        if (invalidateCache)
        {
            await InvalidateCacheForConcertResultsAsync(concertId, cancellationToken);
        }
    }
    
    private async Task InvalidateCacheForConcertResultsAsync(string concertId, CancellationToken cancellationToken)
    {
        // Invalidate the cache for this concert's results, so that the next request will get the updated results
        await outputCacheStore.EvictByTagAsync(CacheTags.SetlistGameResultForConcert(concertId), cancellationToken);
    }
}