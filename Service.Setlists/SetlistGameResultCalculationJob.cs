using Common.Telemetry;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Quartz;
using Service.Setlists.Data;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Service.Setlists;

[QuartzJob(
    Name = JobName,
    Group = "LPshows",
    Description = "Calculates the results of the setlist guessing game for a concert and saves them to the database.")]
[PersistJobDataAfterExecution]
[DisallowConcurrentExecution]
public class SetlistGameResultCalculationJob(SetlistGuessService guessService, SetlistGameResultService gameResultService, ILogger<SetlistGameResultCalculationJob> logger) : IJob<CalculateSetlistGameResultJobParams>
{
    public const string JobName = "CalculateSetlistGameResults";
    
    public async ValueTask Execute(IJobExecutionContext context, CalculateSetlistGameResultJobParams input,
        CancellationToken cancellationToken = new())
    {
        var concertId = input.ConcertId;
        var triggeredByUserId = input.TriggeredByUserId;
        var triggeredByUsername = input.TriggeredByUsername;
        Log.CalculateSetlistGameResultJobStarted(logger, concertId, triggeredByUserId, triggeredByUsername);

        // Load the setlist
        var evaluationSetlistId = await guessService.GetEvaluationSetlistAsync(concertId, cancellationToken)
            ?? throw new EvaluationSetlistNotFoundException(concertId);
        var evaluationSetlist = await guessService.GetSetlistForScoringAsync(evaluationSetlistId, cancellationToken)
            ?? throw new SetlistNotFoundException(evaluationSetlistId);
        
        // check if the results have already been calculated for this concert
        var alreadyHasResults = await gameResultService.GetLeaderboardForConcertAsync(concertId, cancellationToken).AnyAsync(cancellationToken);
        if (alreadyHasResults)
        {
            Log.CalculateSetlistGameResultJobResultsAlreadyExist(logger, concertId);
        }
        
        // calculate the results for all users
        var finalResults = await guessService
            .GetByConcertIdAsync(concertId, cancellationToken)
            .Select(guess => ProcessGuessAsync(guess, evaluationSetlist, cancellationToken))
            .ToListAsync(cancellationToken);
        
        // save the results
        await gameResultService.SaveMultipleAsync(concertId, finalResults, cancellationToken);
        
        var numberOfResults = finalResults.Count;
        var bestGuess = finalResults.OrderByDescending(r => r.result.TotalPoints).FirstOrDefault();
        var highscore = bestGuess.result?.TotalPoints ?? 0;
        var winnerUserId = bestGuess.guess?.UserId;
        Log.CalculateSetlistGameResultJobCompleted(logger, concertId, numberOfResults, highscore, winnerUserId);
        
        context.Result = numberOfResults == 0 ? JobRunReport.Skipped("No guesses found for this concert.") 
            : JobRunReport.Succeeded($"Calculated and saved {numberOfResults} results. Highscore: {highscore}, Winner: {winnerUserId}");
        
        // Trigger the notification job to send result emails to users
        if (!alreadyHasResults)
        {
            var notificationJobParams = new SendSetlistGameResultJobParams(concertId);
            var jobKey = new JobKey(
                SetlistGameSendResultNotificationsJob.JobName,
                "LPshows");
            await context.Scheduler.TriggerJob(jobKey, notificationJobParams, cancellationToken);
        }
    }
    
    private (SetlistGuessBo guess, FinalScoreResult result) ProcessGuessAsync(SetlistGuessBo guess, SetlistBo evaluationSetlist, CancellationToken cancellationToken)
    {
        using var activity = ActivitySourceProvider.Default.StartActivity();
        activity?.AddTag("concertId", guess.ConcertId);
        activity?.AddTag("userId", guess.UserId);
        activity?.AddTag("evaluationSetlistId", evaluationSetlist.Id);
        
        return (guess, guessService.CalculateScore(guess, evaluationSetlist));
    }
}