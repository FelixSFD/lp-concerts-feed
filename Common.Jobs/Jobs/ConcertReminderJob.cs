using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Microsoft.Extensions.Logging;
using Quartz;
using Service.PushNotifications;
using Service.PushNotifications.Notifications;

namespace Common.Jobs.Jobs;

/// <summary>Broadcasts reminders for concerts starting within the next hour.</summary>
[QuartzJob(Name = "ConcertReminder", Group = "LPshows")]
[CronTrigger("0 1/5 * ? * *", Name = "ConcertReminder-every-five-minutes")]
[DisallowConcurrentExecution]
public sealed class ConcertReminderJob(
    IConcertNotificationHistoryRepository history,
    IPushNotificationSender sender,
    TimeProvider timeProvider,
    ILogger<ConcertReminderJob> logger) : IJob
{
    /// <inheritdoc />
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var candidates = await history.FindDueRemindersAsync(timeProvider.GetUtcNow(), cancellationToken: cancellationToken);
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                // Recheck the time, concert status and history just before each broadcast.
                var current = await history.FindDueRemindersAsync(timeProvider.GetUtcNow(), candidate.Id, cancellationToken);
                var concert = current.SingleOrDefault();
                if (concert == null)
                    continue;

                await sender.SendNotificationAsync(new ConcertReminderNotification
                {
                    ConcertId = concert.Id,
                    CityName = concert.Venue.City.Name
                }, cancellationToken: cancellationToken);

                // The sender handles individual device failures; this records a completed broadcast attempt,
                // not a guarantee of delivery. A crash before this write can cause a repeat broadcast.
                await history.AddAsync(new ConcertNotificationHistoryDo
                {
                    ConcertId = concert.Id,
                    EventType = ConcertNotificationEventType.Reminder,
                    SentAt = timeProvider.GetUtcNow()
                }, cancellationToken);
                Log.ConcertReminderSent(logger, concert.Id);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                Log.ConcertReminderFailed(logger, candidate.Id, exception);
            }
        }
    }
}
