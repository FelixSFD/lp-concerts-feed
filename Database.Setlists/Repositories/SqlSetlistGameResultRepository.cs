using System.Data;
using Common.Utils.Diagnostics;
using Database.Setlists.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Database.Setlists.Repositories;

/// <summary>MySQL store for saved setlist game results.</summary>
public class SqlSetlistGameResultRepository(SetlistsDbContext db) : ISetlistGameResultRepository
{
    /// <inheritdoc />
    public Task<SetlistGameResultDo?> GetAsync(string concertId, string userId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);
        activity?.AddTag("userId", userId);
        
        return db.SetlistGameResults.AsNoTracking().AsSingleQuery()
            .SingleOrDefaultAsync(r => r.ConcertId == concertId && r.UserId == userId && r.DeletedAt == null,
                cancellationToken);
    }
    
    /// <inheritdoc />
    public IAsyncEnumerable<SetlistGameResultDo> GetConcertResultsAsync(string concertId, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concertId);
        
        return db.SetlistGameResults.AsNoTracking().AsSingleQuery()
            .Where(r => r.ConcertId == concertId && r.DeletedAt == null)
            .AsAsyncEnumerable();
    }
    
    /// <inheritdoc />
    public async IAsyncEnumerable<SetlistGameResultDo> GetConcertResultsAsync(IAsyncEnumerable<string> concertIds, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        
        var concertIdList = await concertIds.ToListAsync(cancellationToken);
        
        activity?.AddTag("concertIds", concertIdList);
        
        foreach (var setlistGameResultDo in db.SetlistGameResults.AsNoTracking().AsSingleQuery()
                     .Where(r => concertIdList.Contains(r.ConcertId) && r.DeletedAt == null))
            yield return setlistGameResultDo;
    }

    /// <inheritdoc />
    public async Task ReplaceAsync(SetlistGameResultDo result, IReadOnlyList<SetlistGuessEntryDo> prediction,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", result.ConcertId);
        activity?.AddTag("userId", result.UserId);
        
        var strategy = db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                DetachResult(result);
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                // Serialize replacements even when the result does not yet exist.
                await using var command = db.Database.GetDbConnection().CreateCommand();
                command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
                command.CommandText = "SELECT `Id` FROM `Concert` WHERE `Id` = @id AND `DeletedAt` IS NULL FOR UPDATE";
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@id";
                parameter.DbType = DbType.String;
                parameter.Value = result.ConcertId;
                command.Parameters.Add(parameter);
                if (await command.ExecuteScalarAsync(cancellationToken) is null)
                    throw new GuessConcertNotFoundException(result.ConcertId);

                var guessExists = await db.SetlistGuesses.AsNoTracking()
                    .AnyAsync(g => g.ConcertId == result.ConcertId && g.UserId == result.UserId, cancellationToken);
                var entries = await db.SetlistGuessEntries.AsNoTracking().IgnoreAutoIncludes()
                    .Where(e => e.ConcertId == result.ConcertId && e.UserId == result.UserId)
                    .OrderBy(e => e.Position).ToArrayAsync(cancellationToken);
                if (!guessExists || entries.Length != prediction.Count || entries.Where((entry, index) =>
                        entry.Position != prediction[index].Position || entry.SongId != prediction[index].SongId ||
                        entry.SongVariantId != prediction[index].SongVariantId ||
                        entry.SongMashupId != prediction[index].SongMashupId).Any())
                    throw new SetlistGuessConflictException("The guess changed while its result was being calculated.");

                var previous = await db.SetlistGameResults.IgnoreAutoIncludes().AsNoTracking()
                    .SingleOrDefaultAsync(r => r.ConcertId == result.ConcertId && r.UserId == result.UserId,
                        cancellationToken);
                if (previous is not null)
                {
                    result.Id = previous.Id;
                    result.CreatedAt = previous.CreatedAt;
                    result.UpdatedAt = DateTimeOffset.UtcNow;
                    foreach (var detail in result.Details) detail.ResultId = result.Id;
                }

                await db.SetlistGameResults.Where(r => r.ConcertId == result.ConcertId && r.UserId == result.UserId)
                    .ExecuteDeleteAsync(cancellationToken);
                db.SetlistGameResults.Add(result);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
        }
        finally
        {
            DetachResult(result);
        }
    }

    private void DetachResult(SetlistGameResultDo result)
    {
        db.Entry(result).State = EntityState.Detached;
        foreach (var detail in result.Details) db.Entry(detail).State = EntityState.Detached;
    }
}


