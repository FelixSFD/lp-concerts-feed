using System.Data;
using System.Data.Common;
using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Database.Setlists.Repositories;

/// <summary>MySQL implementation of the setlist guessing store.</summary>
public class SqlSetlistGuessRepository(SetlistsDbContext db) : ISetlistGuessRepository
{
    /// <inheritdoc />
    public async Task<SetlistGuessDo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(GetAsync)}");
        activity?.SetTag("concertId", concertId);
        await EnsureConcertExistsAsync(concertId, cancellationToken);
        return await GuessWithCatalog()
            .SingleOrDefaultAsync(g => g.ConcertId == concertId && g.UserId == userId, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<SetlistGuessDo> GetByConcertIdAsync(string concertId) =>
        GuessWithCatalog().Where(g => g.ConcertId == concertId).AsAsyncEnumerable();

    /// <inheritdoc />
    public async Task<bool> CatalogItemsExistAsync(IReadOnlyCollection<SetlistGuessEntryDo> entries, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("entryCount", entries.Count);
        var songs = entries.Where(e => e.SongId.HasValue).Select(e => e.SongId!.Value).Distinct().ToArray();
        var variants = entries.Where(e => e.SongVariantId.HasValue).Select(e => e.SongVariantId!.Value).Distinct().ToArray();
        var mashups = entries.Where(e => e.SongMashupId.HasValue).Select(e => e.SongMashupId!.Value).Distinct().ToArray();
        return await db.Songs.CountAsync(s => songs.Contains(s.Id), cancellationToken) == songs.Length
            && await db.SongVariants.CountAsync(v => variants.Contains(v.Id), cancellationToken) == variants.Length
            && await db.SongMashups.CountAsync(m => mashups.Contains(m.Id), cancellationToken) == mashups.Length;
    }

    /// <inheritdoc />
    public async Task<(SetlistGuessDo Guess, bool Created)> ReplaceAsync(string concertId, string userId,
        IReadOnlyList<SetlistGuessEntryDo> entries, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(ReplaceAsync)}");
        activity?.SetTag("concertId", concertId);
        activity?.SetTag("entryCount", entries.Count);
        var strategy = db.Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async () =>
        {
            if (attempt++ > 0)
                db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await EnsureConcertPlannedAsync(concertId, cancellationToken);
            await EnsureGuessNotScoredAsync(concertId, userId, cancellationToken);
            var guess = await db.SetlistGuesses.Include(g => g.Entries)
                .SingleOrDefaultAsync(g => g.ConcertId == concertId && g.UserId == userId, cancellationToken);
            var created = guess is null;
            if (guess is null)
            {
                guess = new SetlistGuessDo { ConcertId = concertId, UserId = userId, CreatedAt = DateTimeOffset.UtcNow };
                db.SetlistGuesses.Add(guess);
            }
            else
            {
                db.SetlistGuessEntries.RemoveRange(guess.Entries);
                // Delete first so replacing a position or reordering an item cannot violate unique indexes.
                await db.SaveChangesAsync(cancellationToken);
                guess.Entries.Clear();
                guess.UpdatedAt = DateTimeOffset.UtcNow;
            }

            foreach (var entry in entries)
            {
                entry.Guess = guess;
                guess.Entries.Add(entry);
            }
            await db.SaveChangesAsync(cancellationToken);
            var saved = await GuessWithCatalog()
                .SingleAsync(g => g.ConcertId == concertId && g.UserId == userId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return (saved, created);
        });
    }

    private IQueryable<SetlistGuessDo> GuessWithCatalog() =>
        db.SetlistGuesses.AsNoTracking().IgnoreAutoIncludes()
            .Include(g => g.Entries).ThenInclude(e => e.Song).ThenInclude(s => s!.Album)
            .Include(g => g.Entries).ThenInclude(e => e.SongVariant).ThenInclude(v => v!.Song).ThenInclude(s => s.Album)
            .Include(g => g.Entries).ThenInclude(e => e.SongMashup);

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(DeleteAsync)}");
        activity?.SetTag("concertId", concertId);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await EnsureConcertPlannedAsync(concertId, cancellationToken);
            await EnsureGuessNotScoredAsync(concertId, userId, cancellationToken);
            var deleted = await db.SetlistGuesses.Where(g => g.ConcertId == concertId && g.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            foreach (var entry in db.ChangeTracker.Entries<SetlistGuessEntryDo>()
                         .Where(e => e.Entity.ConcertId == concertId && e.Entity.UserId == userId).ToArray())
                entry.State = EntityState.Detached;
            foreach (var guess in db.ChangeTracker.Entries<SetlistGuessDo>()
                         .Where(e => e.Entity.ConcertId == concertId && e.Entity.UserId == userId).ToArray())
                guess.State = EntityState.Detached;
            return deleted != 0;
        });
    }

    /// <inheritdoc />
    public async Task<uint?> GetEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(GetEvaluationSetlistAsync)}");
        activity?.SetTag("concertId", concertId);
        await EnsureConcertExistsAsync(concertId, cancellationToken);
        return await db.Setlists.AsNoTracking().Where(s => s.ConcertId == concertId && s.IsMainSetlist)
            .Select(s => (uint?)s.Id).SingleOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SetEvaluationSetlistAsync(string concertId, uint setlistId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(SetEvaluationSetlistAsync)}");
        activity?.SetTag("concertId", concertId);
        activity?.SetTag("setlistId", setlistId);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockConcertAsync(concertId, cancellationToken);
            if (!await db.Setlists.AnyAsync(s => s.ConcertId == concertId && s.Id == setlistId, cancellationToken))
                return false;
            await db.Setlists.Where(s => s.ConcertId == concertId && s.IsMainSetlist)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.IsMainSetlist, false), cancellationToken);
            var updated = await db.Setlists.Where(s => s.ConcertId == concertId && s.Id == setlistId)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.IsMainSetlist, true), cancellationToken);
            if (updated == 0)
                return false;
            await transaction.CommitAsync(cancellationToken);
            return true;
        });
    }

    /// <inheritdoc />
    public async Task<bool> DeleteEvaluationSetlistAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity($"{nameof(SqlSetlistGuessRepository)}.{nameof(DeleteEvaluationSetlistAsync)}");
        activity?.SetTag("concertId", concertId);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockConcertAsync(concertId, cancellationToken);
            var cleared = await db.Setlists.Where(s => s.ConcertId == concertId && s.IsMainSetlist)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.IsMainSetlist, false), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return cleared != 0;
        });
    }

    private async Task EnsureGuessNotScoredAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        if (await db.SetlistGameResults.IgnoreAutoIncludes().AnyAsync(
                result => result.ConcertId == concertId && result.UserId == userId, cancellationToken))
            throw new SetlistGuessConflictException("A guess with a saved result cannot be changed or deleted.");
    }

    private async Task EnsureConcertExistsAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            if (await ReadConcertStatusAsync(concertId, false, cancellationToken) is null)
                throw new GuessConcertNotFoundException(concertId);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private async Task LockConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        
        if (await ReadConcertStatusAsync(concertId, true, cancellationToken) is null)
            throw new GuessConcertNotFoundException(concertId);
    }

    private async Task EnsureConcertPlannedAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        
        var status = await ReadConcertStatusAsync(concertId, true, cancellationToken)
            ?? throw new GuessConcertNotFoundException(concertId);
        // ConcertStatus.Planned is stored as zero by ToursDbContext.
        if (status != 0)
            throw new GuessingClosedException();
    }

    private async Task<int?> ReadConcertStatusAsync(string concertId, bool forUpdate, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.SetTag("concertId", concertId);
        
        await using DbCommand command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "SELECT `Status` FROM `Concert` WHERE `Id` = @id AND `DeletedAt` IS NULL"
            + (forUpdate ? " FOR UPDATE" : "");
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@id";
        parameter.DbType = DbType.String;
        parameter.Value = concertId;
        command.Parameters.Add(parameter);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToInt32(value);
    }
}
