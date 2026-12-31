using Common.Telemetry;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Quartz;
using Service.Email;
using Service.Email.DataStructure;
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
public class SetlistGameSendResultNotificationsJob(SetlistGameResultService gameResultService, EmailService emailService, ILogger<SetlistGameSendResultNotificationsJob> logger) : IJob<CalculateSetlistGameResultJobParams>
{
    public const string JobName = "SendSetlistGameResults";
    
    public async ValueTask Execute(IJobExecutionContext context, CalculateSetlistGameResultJobParams input,
        CancellationToken cancellationToken = new())
    {
        var concertId = input.ConcertId;

        var leaderboardEntries = await gameResultService.GetLeaderboardForConcertAsync(concertId, cancellationToken)
            .OrderByDescending(entry => entry.TotalPoints)
            .ThenByDescending(entry => entry.CorrectPositionsCount)
            .ThenByDescending(entry => entry.CorrectSongsCount)
            .Select((entry, index) => (entry: entry, rank: index + 1)) // Add rank (1-based index)
            .ToListAsync(cancellationToken);
        
        await SendResultMails(leaderboardEntries, cancellationToken);
    }
    
    private async Task SendResultMails(List<(ConcertLeaderboardEntry entry, int rank)> leaderboardEntries, CancellationToken cancellationToken)
    {
        foreach (var leaderboardEntry in leaderboardEntries)
        {
            Console.WriteLine($"Sending result mail to user {leaderboardEntry.entry.UserId} with rank {leaderboardEntry.rank}");
            
            var message = new EmailMessageBo
            {
                FromLabel = "Guess The Set",
                FromAddress = "no-reply@lpshows.live",
                To = [("felixsfd@icloud.com", "TODO")], // TODO: load from Cognito!
                Subject = "Guess The Set - Your Results",
                Body = $"Hello {leaderboardEntry.entry.UserId},\n\n" +
                       $"You participated in the Guess The Set game for the latest concert and achieved rank {leaderboardEntry.rank} with a total of {leaderboardEntry.entry.TotalPoints} points.\n\n" +
                       $"Correct Positions: {leaderboardEntry.entry.CorrectPositionsCount}\n" +
                       $"Correct Songs: {leaderboardEntry.entry.CorrectSongsCount}\n\n" +
                       $"Thank you for playing!"
            };
            
            await emailService.SendMail(message, cancellationToken);
        }
    }
}