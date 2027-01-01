using Database.Tours;
using Database.Tours.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

/// <summary>Polls durable concert broadcast records and publishes pending Live Activity updates.</summary>
internal sealed class ConcertLiveBroadcastWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ConcertLiveBroadcastWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ConcertLiveBroadcastProcessor>()
                    .ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to process concert Live Activity broadcasts.");
            }

            await Task.Delay(PollInterval, timeProvider, stoppingToken);
        }
    }
}

/// <summary>Claims and processes durable concert broadcast work.</summary>
internal sealed class ConcertLiveBroadcastProcessor(
    ToursDbContext dbContext,
    IApnsBroadcastClient apns,
    IPushNotificationSender pushSender,
    TimeProvider timeProvider,
    ILogger<ConcertLiveBroadcastProcessor> logger)
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(5);
    private const int BatchSize = 1;

    /// <summary>Processes one batch of due broadcast records.</summary>
    public async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var claimed = await ClaimAsync(now, cancellationToken);
        foreach (var (id, owner) in claimed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            dbContext.ChangeTracker.Clear();
            try
            {
                await ProcessAsync(id, owner, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed processing live broadcast {BroadcastId}; it will be retried.", id);
                await ScheduleRetryAsync(id, owner, cancellationToken);
            }
        }
    }

    private async Task<List<(string Id, string Owner)>> ClaimAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var candidates = await dbContext.ConcertLiveBroadcasts.AsNoTracking()
            .Where(b => b.ClosedAt == null &&
                        (b.NextAttemptAt == null || b.NextAttemptAt <= now) &&
                        (b.LeaseExpiresAt == null || b.LeaseExpiresAt <= now) &&
                        (b.ChannelId == null || b.AnnouncedAt == null ||
                         !dbContext.ConcertLiveStatuses.Any(s => s.ConcertId == b.ConcertId) ||
                         dbContext.ConcertLiveStatuses.Any(s => s.ConcertId == b.ConcertId &&
                             (s.Revision > b.LastDeliveredRevision ||
                              s.Status == ConcertLivePhase.Finished || s.Status == ConcertLivePhase.Cancelled))))
            .OrderBy(b => b.CreatedAt)
            .Select(b => b.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var claimed = new List<(string Id, string Owner)>();
        foreach (var id in candidates)
        {
            var owner = Guid.NewGuid().ToString("D");
            var updated = await dbContext.ConcertLiveBroadcasts
                .Where(b => b.Id == id && b.ClosedAt == null &&
                            (b.NextAttemptAt == null || b.NextAttemptAt <= now) &&
                            (b.LeaseExpiresAt == null || b.LeaseExpiresAt <= now))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(b => b.LeaseOwner, owner)
                    .SetProperty(b => b.LeaseExpiresAt, now.Add(LeaseDuration)), cancellationToken);
            if (updated == 1) claimed.Add((id, owner));
        }

        return claimed;
    }

    private async Task ProcessAsync(string id, string owner, CancellationToken cancellationToken)
    {
        var broadcast = await dbContext.ConcertLiveBroadcasts
            .SingleOrDefaultAsync(b => b.Id == id && b.LeaseOwner == owner, cancellationToken);
        if (broadcast is null) return;

        var status = await dbContext.ConcertLiveStatuses.SingleOrDefaultAsync(
            s => s.ConcertId == broadcast.ConcertId, cancellationToken);
        if (broadcast.ChannelId is null)
        {
            status ??= new ConcertLiveStatusDo
            {
                ConcertId = broadcast.ConcertId,
                Status = ConcertLivePhase.Planned,
                UpdatedAt = timeProvider.GetUtcNow()
            };
            if (dbContext.Entry(status).State == EntityState.Detached)
                dbContext.ConcertLiveStatuses.Add(status);

            var channelId = await apns.CreateChannelAsync(cancellationToken);

            broadcast.ChannelId = channelId;
            broadcast.LastDeliveredRevision = -1;
            status.BroadcastChannelId = channelId;
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                try
                {
                    await apns.DeleteChannelAsync(channelId, CancellationToken.None);
                }
                catch (Exception cleanupException)
                {
                    logger.LogWarning(cleanupException, "Could not clean up unpersisted APNs channel {ChannelId}.", channelId);
                }

                throw;
            }
        }
        else if (status is null)
        {
            status = new ConcertLiveStatusDo
            {
                ConcertId = broadcast.ConcertId,
                Status = ConcertLivePhase.Planned,
                BroadcastChannelId = broadcast.ChannelId,
                UpdatedAt = timeProvider.GetUtcNow()
            };
            dbContext.ConcertLiveStatuses.Add(status);
            broadcast.LastDeliveredRevision = -1;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (broadcast.AnnouncedAt is null)
        {
            var announced = await pushSender.SendNotificationToAllAsync(
                new LiveActivityChannelAvailableNotification(broadcast.ConcertId, broadcast.ChannelId!), cancellationToken);
            if (!announced)
                throw new InvalidOperationException("The Live Activity channel announcement was not accepted for all devices.");
            broadcast.AnnouncedAt = timeProvider.GetUtcNow();
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (status.Revision > broadcast.LastDeliveredRevision)
        {
            var timestamp = NextApnsTimestamp(broadcast.LastAttemptTimestamp, timeProvider.GetUtcNow());
            broadcast.LastAttemptTimestamp = timestamp;
            await dbContext.SaveChangesAsync(cancellationToken);

            await apns.SendAsync(broadcast.ChannelId!, status.ToBo(),
                DateTimeOffset.FromUnixTimeSeconds(timestamp), cancellationToken);
            broadcast.LastDeliveredRevision = status.Revision;
            broadcast.FailedAttempts = 0;
            broadcast.NextAttemptAt = null;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        if (status.Status is ConcertLivePhase.Finished or ConcertLivePhase.Cancelled)
        {
            await apns.DeleteChannelAsync(broadcast.ChannelId!, cancellationToken);
            broadcast.ClosedAt = timeProvider.GetUtcNow();
        }

        broadcast.LeaseOwner = null;
        broadcast.LeaseExpiresAt = null;
        broadcast.NextAttemptAt = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task ScheduleRetryAsync(string id, string owner, CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();
        var broadcast = await dbContext.ConcertLiveBroadcasts
            .SingleOrDefaultAsync(b => b.Id == id && b.LeaseOwner == owner, cancellationToken);
        if (broadcast is null) return;

        broadcast.FailedAttempts = Math.Min(broadcast.FailedAttempts + 1, 20);
        var delaySeconds = Math.Min(15 * 60, 5 * Math.Pow(2, Math.Min(broadcast.FailedAttempts - 1, 8)));
        broadcast.NextAttemptAt = timeProvider.GetUtcNow().AddSeconds(delaySeconds);
        broadcast.LeaseOwner = null;
        broadcast.LeaseExpiresAt = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static long NextApnsTimestamp(long? lastAttempt, DateTimeOffset now)
    {
        var current = now.ToUnixTimeSeconds();
        return lastAttempt is { } previous && previous >= current ? checked(previous + 1) : current;
    }
}






