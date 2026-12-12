using Common.Database.MySql.Repositories;
using Database.Users.DataObjects;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace Database.Users.Repositories;

/// <summary>MySQL implementation of the device token repository.</summary>
public class SqlDeviceTokenRepository(UsersDbContext dbContext)
    : SingleKeySqlRepositoryBase<DeviceTokenDo, string>(dbContext, dbContext.DeviceTokens), IDeviceTokenRepository
{
    /// <inheritdoc />
    public Task<DeviceTokenDo?> FindByTokenAsync(string platform, string token, CancellationToken cancellationToken = default) =>
        dbContext.DeviceTokens.SingleOrDefaultAsync(d => d.Platform == platform && d.Token == token, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<DeviceTokenDo> FindRecipientsAsync(string platform, string? userId = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var query = dbContext
            .DeviceTokens
            .AsNoTracking()
            .Where(d => d.Platform == platform)
            .Where(d => d.ExpiresAt == null || d.ExpiresAt > DateTimeOffset.UtcNow);
        
        if (userId is not null)
            query = query.Where(d => d.UserId == userId);

        await foreach (var device in query.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            // MySQL string comparisons may ignore case or trailing spaces; identifiers must match exactly.
            if (string.Equals(device.Platform, platform, StringComparison.Ordinal) &&
                (userId is null || string.Equals(device.UserId, userId, StringComparison.Ordinal)))
                yield return device;
        }
    }

    /// <inheritdoc />
    public override void Update(DeviceTokenDo data)
    {
        var entry = dbContext.Entry(data);
        if (entry.State == EntityState.Detached)
        {
            base.Update(data);
            return;
        }

        // The entire settings set is replaced, but unchanged usage data is not overwritten.
        entry.Property(d => d.UserId).IsModified = true;
        entry.Property(d => d.ReceiveConcertReminders).IsModified = true;
        entry.Property(d => d.ConcertRemindersStatus).IsModified = true;
        entry.Property(d => d.ReceiveMainStageTimeUpdates).IsModified = true;
        entry.Property(d => d.MainStageTimeUpdatesStatus).IsModified = true;
        entry.Property(d => d.ReceiveSetlistSongPremiereAlerts).IsModified = true;
    }

    /// <inheritdoc />
    public async Task<bool> TryAddAsync(DeviceTokenDo deviceToken, CancellationToken cancellationToken = default)
    {
        Add(deviceToken);
        try
        {
            await SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 } &&
                                                  exception.Entries.Count == 1 && ReferenceEquals(exception.Entries[0].Entity, deviceToken))
        {
            // Only a collision on this token is recoverable; other unique-key failures must propagate.
            dbContext.Entry(deviceToken).State = EntityState.Detached;
            if (!await dbContext.DeviceTokens.AnyAsync(d => d.Platform == deviceToken.Platform && d.Token == deviceToken.Token, cancellationToken))
                throw;
            return false;
        }
    }

    /// <inheritdoc />
    protected override Task<DeviceTokenDo> LoadReferences(DeviceTokenDo dataObject) => Task.FromResult(dataObject);
}

