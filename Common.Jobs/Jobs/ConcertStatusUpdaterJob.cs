using System.Diagnostics;
using Common.Utils.Diagnostics;
using LPCalendar.DataStructure;
using LPCalendar.DataStructure.Tours;
using Microsoft.Extensions.Logging;
using Quartz;
using Service.Tours;

namespace Common.Jobs.Jobs;

/// <summary>
/// Quartz job that updates the status of concerts based on their scheduled time and the current time.
/// </summary>
[QuartzJob(
    Name = JobName,
    Group = "LPshows",
    Description = "Updates the status of concerts based on their scheduled time and the current time.")]
[CronTrigger("0 0/5 * ? * *", Name = "ConcertStatusUpdater-every-five-minutes")]
[PersistJobDataAfterExecution]
[DisallowConcurrentExecution]
public class ConcertStatusUpdaterJob(
    ConcertService concertService,
    ILogger<ConcertStatusUpdaterJob> logger) : IJob
{
    private const string JobName = "ConcertStatusUpdater";
    
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = new())
    {
        Log.StartJob(logger, nameof(ConcertStatusUpdaterJob));
        var stopwatch = Stopwatch.StartNew();
        var (processed, updated) = await ProcessPlannedOrRunningConcertsAsync(context.FireTimeUtc, cancellationToken);
        stopwatch.Stop();
        Log.ConcertStatusUpdaterCompleted(logger, processed, updated);
        Log.FinishedJob(logger, nameof(ConcertStatusUpdaterJob), stopwatch.Elapsed.TotalSeconds, context.NextFireTimeUtc);
        
        context.Result = processed == 0 ? JobRunReport.Skipped("No concerts found to process.") 
            : JobRunReport.Succeeded($"Processed {processed} concerts, updated {updated} statuses.");
    }

    private async Task<(int Processed, int Updated)> ProcessPlannedOrRunningConcertsAsync(
        DateTimeOffset referenceDateTime,
        CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("referenceDateTime", referenceDateTime);

        // Load concert in status "planned" and check if they have already started
        var searchStartDate = referenceDateTime.AddDays(-1); // Search for concerts that started in the last 24 hours (in case the job didn't run on time)
        var searchEndDate = referenceDateTime.AddDays(1);
        var searchStartDateOnly = new DateOnly(searchStartDate.Year, searchStartDate.Month, searchStartDate.Day);
        var searchEndDateOnly = new DateOnly(searchEndDate.Year, searchEndDate.Month, searchEndDate.Day);
        var concertFilter = new GetConcertsFilterDto
        {
            After = searchStartDateOnly,
            Before = searchEndDateOnly,
            StatusIn = [ConcertDto.ConcertStatusValue.Planned, ConcertDto.ConcertStatusValue.Running]
        };

        Log.ConcertStatusUpdaterSearching(logger, searchStartDateOnly, searchEndDateOnly, referenceDateTime);
        var processed = 0;
        var updated = 0;
        var updatedConcerts = new List<(ConcertDetailsBo Concert, ConcertDto.ConcertStatusValue? NewStatus)>();
        await foreach (var concertsWithDetail in concertService
                           .GetConcertsWithDetails(cancellationToken, concertFilter))
        {
            processed++;
            var concertAndStatus = GetNewStatus(concertsWithDetail, referenceDateTime);
            if (concertAndStatus.NewStatus.HasValue)
            {
                updatedConcerts.Add(concertAndStatus);
                updated++;
            }
        }
        
        foreach (var groupedConcertUpdates in updatedConcerts
                     .Where(upd => upd.NewStatus.HasValue)
                     .GroupBy(upd => upd.NewStatus)
                     .Where(grp => grp.Key.HasValue))
        {
            await concertService.UpdateConcertStatusAsync(groupedConcertUpdates.Select(upd => upd.Concert), groupedConcertUpdates.Key!.Value, cancellationToken);
        }

        return (processed, updated);
    }

    /// <summary>
    /// Calculates the new status of a concert based on its scheduled time and the reference date/time and sets it in the business object
    /// </summary>
    /// <param name="concert">The concert business object to update</param>
    /// <param name="referenceDateTime">The reference date and time to compare against</param>
    /// <returns>Whether the concert status changed</returns>
    private (ConcertDetailsBo Concert, ConcertDto.ConcertStatusValue? NewStatus) GetNewStatus(ConcertDetailsBo concert, DateTimeOffset referenceDateTime)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", concert.Id);
        activity?.AddTag("currentStatus", concert.Status);
        activity?.AddTag("referenceDateTime", referenceDateTime);

        if (concert.Status is ConcertDto.ConcertStatusValue.Cancelled or ConcertDto.ConcertStatusValue.Past)
        {
            // Do not change the status of past or canceled concerts
            Log.ConcertStatusUpdaterSkipped(logger, concert.Id, concert.Status.ToString());
            return (concert, null);
        }

        var computedStartTime = concert.ComputedStartTime;
        var computedEndTime = concert.ExpectedEndTime + TimeSpan.FromMinutes(15); // Add a 15-minute buffer to the expected end time
        var previousStatus = concert.Status;
        if (computedStartTime <= referenceDateTime && previousStatus == ConcertDto.ConcertStatusValue.Planned)
        {
            // The concert has started, update its status to "running"
            concert.Status = ConcertDto.ConcertStatusValue.Running;
        } else if (computedEndTime <= referenceDateTime)
        {
            // The concert probably has ended, update its status to "finished"
            concert.Status = ConcertDto.ConcertStatusValue.Past;
        }

        if (concert.Status == previousStatus)
        {
            Log.ConcertStatusUpdaterUnchanged(
                logger,
                concert.Id,
                concert.Status.ToString(),
                computedStartTime,
                computedEndTime,
                referenceDateTime);
            return (concert, null);
        }

        Log.ConcertStatusUpdaterStatusChanged(
            logger,
            concert.Id,
            previousStatus.ToString(),
            concert.Status.ToString(),
            referenceDateTime);
        return (concert, concert.Status);
    }
}