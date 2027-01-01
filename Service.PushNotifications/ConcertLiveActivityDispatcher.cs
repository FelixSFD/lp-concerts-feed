using Database.Tours;
using Database.Tours.DataObjects;
using dotAPNS;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications;

/// <summary>Delivers the latest durable concert revision to registered activities.</summary>
/// <remarks>
/// Registrations retain their last delivered revision, so updates may be coalesced without
/// losing the latest state. An atomic lease serializes sends per activity across instances.
/// </remarks>
public sealed class ConcertLiveActivityDispatcher(
    ToursDbContext db, ILiveActivityApnsSender sender, TimeProvider clock, ILogger<ConcertLiveActivityDispatcher> logger)
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Processes at most one bounded batch of outstanding activity updates.</summary>
    public async Task ProcessBatchAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var seconds = now.ToUnixTimeSeconds();
        await db.ConcertLiveActivityRegistrations.Where(r => r.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        var ids = await db.ConcertLiveActivityRegistrations.AsNoTracking()
            .Where(r => r.ExpiresAt > now && (r.NextAttemptAt == null || r.NextAttemptAt <= now) &&
                        (r.LeaseExpiresAt == null || r.LeaseExpiresAt <= now) &&
                        (r.LastAttemptTimestamp == null || r.LastAttemptTimestamp < seconds) &&
                        db.ConcertLiveStatuses.Any(s => s.ConcertId == r.ConcertId && s.Revision > r.LastDeliveredRevision) &&
                        db.Concerts.Any(c => c.Id == r.ConcertId && c.DeletedAt == null))
            .OrderBy(r => r.NextAttemptAt).ThenBy(r => r.Id)
            .Select(r => r.Id).Take(100).ToListAsync(cancellationToken);

        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await ProcessOneAsync(id, cancellationToken);
        }
    }

    private async Task ProcessOneAsync(string id, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var timestamp = now.ToUnixTimeSeconds();
        var lease = Guid.NewGuid().ToString("D");
        var claimed = await db.ConcertLiveActivityRegistrations
            .Where(r => r.Id == id && r.ExpiresAt > now &&
                        (r.NextAttemptAt == null || r.NextAttemptAt <= now) &&
                        (r.LeaseExpiresAt == null || r.LeaseExpiresAt <= now) &&
                        (r.LastAttemptTimestamp == null || r.LastAttemptTimestamp < timestamp))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.LeaseOwner, lease)
                .SetProperty(r => r.LeaseExpiresAt, now.Add(LeaseDuration))
                .SetProperty(r => r.LastAttemptTimestamp, timestamp)
                .SetProperty(r => r.Version, r => r.Version + 1), cancellationToken);
        if (claimed == 0) return;

        var registration = await db.ConcertLiveActivityRegistrations.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == id && r.LeaseOwner == lease, cancellationToken);
        if (registration is null) return;
        var status = await db.ConcertLiveStatuses.AsNoTracking()
            .SingleOrDefaultAsync(s => s.ConcertId == registration.ConcertId, cancellationToken);
        if (status is null || status.Revision <= registration.LastDeliveredRevision)
        {
            await ReleaseLeaseAsync(id, lease, cancellationToken);
            return;
        }

        ApnsResponse? response = null;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(SendTimeout);
            response = await sender.SendAsync(registration.Token, status.ToBo(), DateTimeOffset.FromUnixTimeSeconds(timestamp),
                registration.Sandbox, timeout.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // HTTP exception messages may contain the token in the URL; never log them.
            Log.LiveActivityDeliveryFailed(logger, ex.GetType().Name);
        }

        var owned = db.ConcertLiveActivityRegistrations.Where(r => r.Id == id && r.LeaseOwner == lease && r.Version == registration.Version);
        if (response?.IsSuccessful == true)
        {
            if (status.Status is ConcertLivePhase.Finished or ConcertLivePhase.Cancelled)
                await owned.ExecuteDeleteAsync(cancellationToken);
            else
                await owned.ExecuteUpdateAsync(setters => setters
                    .SetProperty(r => r.LastDeliveredRevision, status.Revision)
                    .SetProperty(r => r.FailedAttempts, 0)
                    .SetProperty(r => r.NextAttemptAt, (DateTimeOffset?)null)
                    .SetProperty(r => r.LeaseOwner, (string?)null)
                    .SetProperty(r => r.LeaseExpiresAt, (DateTimeOffset?)null), cancellationToken);
        }
        else if (response?.Reason is ApnsResponseReason.ExpiredToken or ApnsResponseReason.Unregistered or ApnsResponseReason.BadDeviceToken)
        {
            await owned.ExecuteDeleteAsync(cancellationToken);
        }
        else
        {
            if (response is not null) Log.LiveActivityDeliveryFailed(logger, response.Reason.ToString());
            var failures = Math.Min(registration.FailedAttempts + 1, 10);
            var delay = TimeSpan.FromSeconds(Math.Min(300, 1 << failures));
            var retryAt = clock.GetUtcNow().Add(delay);
            await owned.ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.FailedAttempts, failures)
                .SetProperty(r => r.NextAttemptAt, retryAt)
                .SetProperty(r => r.LeaseOwner, (string?)null)
                .SetProperty(r => r.LeaseExpiresAt, (DateTimeOffset?)null), cancellationToken);
        }

        // A token may have rotated while a request was in flight. Release only this lease,
        // without applying the old request's result to the newly registered token.
        await ReleaseLeaseAsync(id, lease, cancellationToken);
    }

    private Task<int> ReleaseLeaseAsync(string id, string lease, CancellationToken cancellationToken) =>
        db.ConcertLiveActivityRegistrations.Where(r => r.Id == id && r.LeaseOwner == lease)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.LeaseOwner, (string?)null)
                .SetProperty(r => r.LeaseExpiresAt, (DateTimeOffset?)null), cancellationToken);
}

