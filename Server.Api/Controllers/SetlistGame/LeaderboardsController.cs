using Common.Contracts.Generated.Models;
using Common.Utils;
using Common.Utils.Cache;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Server.Api.Cache;
using Service.Setlists;
using Service.Setlists.SetlistGuessing.Scoring;
using Service.Users;

namespace Server.Api.Controllers.SetlistGame;

[ApiController]
[Route("v3/setlist-game/leaderboards")]
public class LeaderboardsController(SetlistGameResultService gameResultService, UserService userService) : ControllerBase
{
    [HttpGet("tours/{tourId}")]
    [OutputCache(PolicyName = CachePolicyNames.SetlistGameResultDynamic, Duration = CacheExpiration.Maximum, Tags = [CacheTags.SetlistGameResultsAll])]
    public async Task<ActionResult<SetlistGuessTourLeaderboardDto>> GetSetlistGuessTourLeaderboard(string tourId, CancellationToken cancellationToken)
    {
        var leaderboardEntries = await gameResultService.GetLeaderboardForTourAsync(tourId, cancellationToken)
            .GroupBy(entry => entry.UserId)
            .Select(group => new ConcertLeaderboardEntry(group.Key, 
                group.Sum(entry => entry.TotalPoints),
                group.Sum(entry => entry.CorrectSongsCount),
                group.Sum(entry => entry.CorrectPositionsCount))
            ).ToListAsync(cancellationToken);
        
        var usersList = await Task.WhenAll(leaderboardEntries.Select(entry => userService.GetUserById(entry.UserId, cancellationToken)));
        var usersById = usersList.ToDictionary(user => user.Id, user => user);
        
        var entryDtos = leaderboardEntries.Select(entry => entry.ToDto(usersById[entry.UserId])).ToList();
        
        var leaderboardDto = new SetlistGuessTourLeaderboardDto
        {
            TourId = tourId,
            Users = entryDtos
        };
        
        return Ok(leaderboardDto);
    }
}