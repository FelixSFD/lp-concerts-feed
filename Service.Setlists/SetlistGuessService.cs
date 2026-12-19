using Database.Setlists.DataObjects;
using Database.Setlists.Repositories;
using LPCalendar.DataStructure.Setlists;
using Service.Setlists.Exceptions;

namespace Service.Setlists;

/// <summary>Validates guesses and manages their persistence.</summary>
public class SetlistGuessService(ISetlistGuessRepository repository)
{
    /// <summary>Returns the current user's guess, if one exists.</summary>
    public async Task<SetlistGuessBo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        var guess = await repository.GetAsync(concertId, userId, cancellationToken);
        return guess is null ? null : DtoMapper.ToDto(guess);
    }

    /// <summary>Creates or replaces the current user's complete ordered guess.</summary>
    public async Task<(SetlistGuessBo Guess, bool Created)> ReplaceAsync(string concertId, string userId,
        IReadOnlyList<SetlistGuessEntryBo>? items, CancellationToken cancellationToken)
    {
        if (items is null || items.Count == 0)
            throw new InvalidSetlistGuessException("At least one entry is required.");

        var seen = new HashSet<(SetlistGuessEntryType, uint)>();
        var entries = new List<SetlistGuessEntryDo>(items.Count);
        foreach (var item in items)
        {
            if (item is null || item.Id == 0 || !Enum.IsDefined(item.Type))
                throw new InvalidSetlistGuessException("Each entry requires a valid type and ID.");
            if (!seen.Add((item.Type, item.Id)))
                throw new InvalidSetlistGuessException("A catalog item cannot occur more than once in a guess.");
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
            throw new InvalidSetlistGuessException("Every entry must reference an existing catalog item.");
        var (guess, created) = await repository.ReplaceAsync(concertId, userId, entries, cancellationToken);
        return (DtoMapper.ToDto(guess), created);
    }

    /// <summary>Withdraws an existing guess while guessing is open.</summary>
    public Task<bool> DeleteAsync(string concertId, string userId, CancellationToken cancellationToken) =>
        repository.DeleteAsync(concertId, userId, cancellationToken);

    /// <summary>Returns the designated setlist for a concert, if any.</summary>
    public Task<uint?> GetEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken) =>
        repository.GetEvaluationSetlistAsync(concertId, cancellationToken);

    /// <summary>Designates a setlist belonging to the concert.</summary>
    public Task<bool> SetEvaluationSetlistAsync(string concertId, uint setlistId, CancellationToken cancellationToken) =>
        repository.SetEvaluationSetlistAsync(concertId, setlistId, cancellationToken);

    /// <summary>Clears a concert's designated setlist.</summary>
    public Task<bool> DeleteEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken) =>
        repository.DeleteEvaluationSetlistAsync(concertId, cancellationToken);
}
