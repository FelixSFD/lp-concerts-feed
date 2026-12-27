using System.Runtime.CompilerServices;
using Common.Utils;
using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using Database.Tours.Repositories;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists;

/// <summary>Validates guesses and manages their persistence.</summary>
public class SetlistGuessService(
    ISetlistGuessRepository repository,
    ISetlistRepository setlistRepository,
    IConcertRepository concertRepository,
    ScoreCalculator scoreCalculator,
    ILogger<SetlistGuessService> logger)
{
    private static readonly TimeSpan GuessingDeadlineOffset = TimeSpan.FromHours(-1);
    
    /// <summary>Returns the current user's guess, if one exists.</summary>
    public async Task<SetlistGuessBo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        var guess = await repository.GetAsync(concertId, userId, cancellationToken);
        Log.SetlistGuessRead(logger, concertId, guess is not null);
        return guess is null ? null : DtoMapper.ToDto(guess);
    }

    /// <summary>Streams every user's guess for a concert, or an empty stream if none exist.</summary>
    /// <remarks>The service and its database context must remain alive while the stream is enumerated.</remarks>
    public async IAsyncEnumerable<SetlistGuessBo> GetByConcertIdAsync(string concertId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        await foreach (var guess in repository.GetByConcertIdAsync(concertId).WithCancellation(cancellationToken))
            yield return DtoMapper.ToDto(guess);
    }

    /// <summary>Returns a user's score against the concert's designated evaluation setlist.</summary>
    public async Task<FinalScoreResult> GetScoreAsync(string concertId, string userId,
        CancellationToken cancellationToken) =>
        (await GetScoreWithGuessAsync(concertId, userId, cancellationToken)).Score;

    /// <summary>Calculates a score and returns the exact guess used for the calculation.</summary>
    public async Task<(FinalScoreResult Score, SetlistGuessBo Guess)> GetScoreWithGuessAsync(string concertId,
        string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);

        var evaluationSetlistId = await GetEvaluationSetlistAsync(concertId, cancellationToken);
        if (evaluationSetlistId is null)
            throw new EvaluationSetlistNotFoundException(concertId);

        var guess = await GetAsync(concertId, userId, cancellationToken);
        if (guess is null)
            throw new SetlistGuessNotFoundException(concertId);

        var evaluationSetlist = await GetSetlistForScoringAsync(evaluationSetlistId.Value, cancellationToken);
        if (evaluationSetlist is null)
            throw new SetlistNotFoundException(evaluationSetlistId.Value);

        return (CalculateScore(guess, evaluationSetlist), guess);
    }

    /// <summary>Loads a setlist once so its score can be reused for multiple guesses.</summary>
    public async Task<SetlistBo?> GetSetlistForScoringAsync(uint setlistId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("setlistId", setlistId);
        
        var setlist = await setlistRepository.GetByPrimaryKeyAsync(setlistId, cancellationToken);
        return setlist is null ? null : DtoMapper.ToDto(setlist);
    }

    /// <summary>Calculates a guess's score against an already loaded setlist.</summary>
    /// <remarks>Reuse the same evaluation setlist when calculating scores for multiple users.</remarks>
    public FinalScoreResult CalculateScore(SetlistGuessBo guess, SetlistBo evaluationSetlist) =>
        scoreCalculator.CalculateScore(guess, evaluationSetlist);

    /// <summary>Creates or replaces the current user's complete ordered guess.</summary>
    public async Task<(SetlistGuessBo Guess, bool Created)> ReplaceAsync(string concertId, string userId,
        IReadOnlyList<SetlistGuessSelectionBo>? items, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        activity?.SetTag("entryCount", items?.Count);
        if (items is null || items.Count == 0)
        {
            Log.SetlistGuessRejected(logger, concertId, "No entries");
            throw new InvalidSetlistGuessException("At least one entry is required.");
        }
        
        // check if the concert exists and is still open for guessing
        var guessingDeadline = await GetDeadlineForConcertAsync(concertId, cancellationToken);
        if (guessingDeadline is null)
        {
            Log.SetlistGuessRejected(logger, concertId, "Concert not found");
            throw new ConcertNotFoundException(concertId);
        }

        if (guessingDeadline.Value < DateTimeOffset.UtcNow)
        {
            Log.SetlistGuessRejected(logger, concertId, "Guessing closed");
            throw new GuessingClosedException();
        }

        // validate the guess
        var seen = new HashSet<(SetlistGuessEntryType, uint)>();
        var entries = new List<SetlistGuessEntryDo>(items.Count);
        foreach (var item in items)
        {
            if (item is null || !Enum.IsDefined(item.Type) ||
                (item.Type == SetlistGuessEntryType.Empty ? item.Id is not null : item.Id is null or 0))
            {
                Log.SetlistGuessRejected(logger, concertId, "Invalid entry");
                throw new InvalidSetlistGuessException("Each entry requires a valid type and ID.");
            }

            if (item.Id is { } id && !seen.Add((item.Type, id)))
            {
                Log.SetlistGuessRejected(logger, concertId, "Duplicate entry");
                throw new InvalidSetlistGuessException("A catalog item cannot occur more than once in a guess.");
            }

            entries.Add(new SetlistGuessEntryDo
            {
                ConcertId = concertId,
                UserId = userId,
                Position = (uint)entries.Count,
                SongId = item.Type == SetlistGuessEntryType.Song ? item.Id : null,
                SongVariantId = item.Type == SetlistGuessEntryType.Variant ? item.Id : null,
                SongMashupId = item.Type == SetlistGuessEntryType.Mashup ? item.Id : null
            });
        }

        if (!await repository.CatalogItemsExistAsync(entries, cancellationToken))
        {
            Log.SetlistGuessRejected(logger, concertId, "Catalog item not found");
            throw new InvalidSetlistGuessException("Every entry must reference an existing catalog item.");
        }

        var (guess, created) = await repository.ReplaceAsync(concertId, userId, entries, cancellationToken);
        Log.SetlistGuessSaved(logger, concertId, entries.Count, created);
        return (DtoMapper.ToDto(guess), created);
    }

    /// <summary>Withdraws an existing guess while guessing is open.</summary>
    public async Task<bool> DeleteAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        var deleted = await repository.DeleteAsync(concertId, userId, cancellationToken);
        Log.SetlistGuessDeleted(logger, concertId, deleted);
        return deleted;
    }

    /// <summary>Returns the designated setlist for a concert, if any.</summary>
    public async Task<uint?> GetEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        var setlistId = await repository.GetEvaluationSetlistAsync(concertId, cancellationToken);
        Log.EvaluationSetlistRead(logger, concertId, setlistId);
        return setlistId;
    }

    /// <summary>Designates a setlist belonging to the concert.</summary>
    public async Task<bool> SetEvaluationSetlistAsync(string concertId, uint setlistId,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        activity?.SetTag("setlistId", setlistId);
        var updated = await repository.SetEvaluationSetlistAsync(concertId, setlistId, cancellationToken);
        Log.EvaluationSetlistSet(logger, concertId, setlistId, updated);
        return updated;
    }

    /// <summary>Clears a concert's designated setlist.</summary>
    public async Task<bool> DeleteEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        var deleted = await repository.DeleteEvaluationSetlistAsync(concertId, cancellationToken);
        Log.EvaluationSetlistCleared(logger, concertId, deleted);
        return deleted;
    }
    
    /// <summary>
    /// Returns the deadline for submitting guesses based on the concert's start time.
    /// </summary>
    /// <param name="concertStartTime">The start time of the concert.</param>
    /// <returns>The deadline for submitting guesses.</returns>
    public DateTimeOffset? GetDeadlineForStartTime(DateTimeOffset concertStartTime) =>
        concertStartTime.Add(GuessingDeadlineOffset);
    
    public async Task<DateTimeOffset?> GetDeadlineForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        
        var concert = await concertRepository.GetByPrimaryKeyAsync(concertId, cancellationToken);
        if (concert is null)
            return null;
        
        // Load venue timezone to convert concert start time to local time
        var venueTimeZoneStr = concert.Venue.TimeZone;
        var venueTimeZone = TimeZoneInfo.FindSystemTimeZoneById(venueTimeZoneStr);

        var postedStartTime = concert.PostedStartTime.ToDateTimeOffset(venueTimeZone);
        var mainStageTime = concert.MainStageTime?.ToDateTimeOffset(venueTimeZone);
        
        return GetDeadlineForStartTime(mainStageTime ?? postedStartTime);
    }
}