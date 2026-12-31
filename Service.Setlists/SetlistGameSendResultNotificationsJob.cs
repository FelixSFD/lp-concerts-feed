using Common.Telemetry;
using LPCalendar.DataStructure.Setlists;
using Microsoft.Extensions.Logging;
using Quartz;
using Service.Email;
using Service.Email.DataStructure;
using Service.Setlists.Data;
using Service.Setlists.Exceptions;
using Service.Setlists.SetlistGuessing.Scoring;
using Service.Users;

namespace Service.Setlists;

[QuartzJob(
    Name = JobName,
    Group = "LPshows",
    Description = "Calculates the results of the setlist guessing game for a concert and saves them to the database.")]
[PersistJobDataAfterExecution]
[DisallowConcurrentExecution]
public class SetlistGameSendResultNotificationsJob(SetlistGameResultService gameResultService, EmailService emailService, UserService userService, ILogger<SetlistGameSendResultNotificationsJob> logger) : IJob<CalculateSetlistGameResultJobParams>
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
        var userIds = leaderboardEntries.Select(e => e.entry.UserId);
        var users = (await userService.GetUsersByIdsAsync(userIds, cancellationToken)).ToDictionary(u => u.Id);
        
        foreach (var leaderboardEntry in leaderboardEntries)
        {
            var username = users.TryGetValue(leaderboardEntry.entry.UserId, out var user) ? user.Username : "User";
            
            Console.WriteLine($"Sending result mail to user {username} ({leaderboardEntry.entry.UserId}) with rank {leaderboardEntry.rank}");

            var messageBody = $"Hello {username},\n\n" +
                              $"You participated in the Guess The Set game for the latest concert and achieved rank {leaderboardEntry.rank} with a total of {leaderboardEntry.entry.TotalPoints} points.\n\n" +
                              $"Correct Positions: {leaderboardEntry.entry.CorrectPositionsCount}\n" +
                              $"Correct Songs: {leaderboardEntry.entry.CorrectSongsCount}\n\n" +
                              $"Thank you for playing!";
            
            await emailService.SendMailToUser("Guess The Set - Your Results", messageBody, leaderboardEntry.entry.UserId, users[leaderboardEntry.entry.UserId].Username, cancellationToken);
        }
    }
}