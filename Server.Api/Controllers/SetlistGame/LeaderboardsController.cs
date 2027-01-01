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

/// <summary>
/// Controller for retrieving leaderboards for the setlist guessing game, including total points, correct songs, and exact positions for each user.
/// </summary>
/// <param name="gameResultService"></param>
/// <param name="userService"></param>
[ApiController]
[Route("v3/setlist-game/leaderboards")]
[CustomResponseCache(Duration = CacheExpiration.Short)]
public class LeaderboardsController(SetlistGameResultService gameResultService, UserService userService) : ControllerBase
{
    /// <summary>
    /// Returns the leaderboard for a specific tour, including each user's total points, correct songs, and exact positions.
    /// </summary>
    /// <param name="tourId">The ID of the tour for which to retrieve the leaderboard.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The leaderboard for the specified tour.</returns>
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
        
        var usersList = await userService.GetUsersByIdsAsync(leaderboardEntries.Select(entry => entry.UserId), cancellationToken);
        var usersById = usersList.ToDictionary(user => user.Id, user => user);
        
        var entryDtos = leaderboardEntries.Select(entry => entry.ToDto(usersById[entry.UserId])).ToList();
        
        var leaderboardDto = new SetlistGuessTourLeaderboardDto
        {
            TourId = tourId,
            Users = [.. OrderLeaderboardEntries(entryDtos)]
        };
        
        return Ok(leaderboardDto);
    }
    
    /// <summary>
    /// Returns the leaderboard for a specific concert, including each user's total points, correct songs, and exact positions.
    /// </summary>
    /// <param name="concertId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("concerts/{concertId}")]
    [OutputCache(PolicyName = CachePolicyNames.SetlistGameResultDynamic, Duration = CacheExpiration.Maximum, Tags = [CacheTags.SetlistGameResultsAll])]
    public async Task<ActionResult<SetlistGuessConcertLeaderboardDto>> GetLeaderboardForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        var leaderboardEntries = await gameResultService.GetLeaderboardForConcertAsync(concertId, cancellationToken)
            .OrderByDescending(entry => entry.TotalPoints)
            .ThenByDescending(entry => entry.CorrectPositionsCount)
            .ThenByDescending(entry => entry.CorrectSongsCount)
            .ToListAsync(cancellationToken);
        
        var usersList = await userService.GetUsersByIdsAsync(leaderboardEntries.Select(entry => entry.UserId), cancellationToken);
        var usersById = usersList.ToDictionary(user => user.Id, user => user);
        
        var entryDtos = leaderboardEntries.Select(entry => entry.ToDto(usersById[entry.UserId])).ToList();
        
        var leaderboardDto = new SetlistGuessConcertLeaderboardDto
        {
            ConcertId = concertId,
            Users = [.. OrderLeaderboardEntries(entryDtos)]
        };
        
        return Ok(leaderboardDto);
    }
    
    private static IEnumerable<SetlistGuessLeaderboardEntryDto> OrderLeaderboardEntries(IEnumerable<SetlistGuessLeaderboardEntryDto> entries)
    {
        return entries.OrderByDescending(entry => entry.TotalPoints)
            .ThenByDescending(entry => entry.ExactPositions)
            .ThenByDescending(entry => entry.CorrectSongs);
    }
}