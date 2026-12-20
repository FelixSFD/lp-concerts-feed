using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Service.Setlists.Exceptions;

namespace Service.Setlists;

/// <summary>Validates guesses and manages their persistence.</summary>
public class SetlistGuessService(ISetlistGuessRepository repository, ILogger<SetlistGuessService> logger)
{
    /// <summary>Returns the current user's guess, if one exists.</summary>
    public async Task<SetlistGuessBo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        var guess = await repository.GetAsync(concertId, userId, cancellationToken);
        Log.SetlistGuessRead(logger, concertId, guess is not null);
        return guess is null ? null : DtoMapper.ToDto(guess);
    }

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
    public async Task<bool> SetEvaluationSetlistAsync(string concertId, uint setlistId, CancellationToken cancellationToken)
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
}
