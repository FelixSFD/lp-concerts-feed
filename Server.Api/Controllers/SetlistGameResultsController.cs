using Common.Contracts.Generated.Models;
using Common.Server.Auth;
using Common.Utils;
using Common.Utils.Cache;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Quartz;
using Server.Api.Auth;
using Server.Api.Cache;
using Service.Setlists;
using Service.Setlists.Data;
using Service.Users;
using Service.Users.DataStructure;
using Service.Users.Exceptions;

namespace Server.Api.Controllers;

/// <summary>Reads saved results and lets administrators explicitly recalculate them.</summary>
[ApiController]
[Route("v3/concerts/{concertId}/setlist-guesses/results")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SetlistGameResultsController(SetlistGameResultService service, UserService userService, ISchedulerFactory schedulerFactory, ILogger<SetlistGameResultsController> logger) : ControllerBase
{
    /// <summary>Returns the authenticated user's saved result, if one exists.</summary>
    [Authorize]
    [HttpGet("users/me")]
    [OutputCache(PolicyName = CachePolicyNames.SetlistGameResultForConcertDynamic, Duration = CacheExpiration.Maximum, Tags = [CacheTags.SetlistGameResultsAll])]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> GetMyResultAsync(string concertId,
        CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await service.GetSavedScoreAsync(concertId, userId, cancellationToken);
        return result is null ? NotFound() : Ok(result.ToDto());
    }
    
    /// <summary>Returns the user's saved result, if one exists.</summary>
    [HttpGet("users/{userId}")]
    [OutputCache(PolicyName = CachePolicyNames.SetlistGameResultForConcertDynamic, Duration = CacheExpiration.Maximum, Tags = [CacheTags.SetlistGameResultsAll])]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> GetGameResultForUserAsync(string concertId, string userId,
        CancellationToken cancellationToken)
    {
        var result = await service.GetSavedScoreAsync(concertId, userId, cancellationToken);
        return result is null ? NotFound() : Ok(result.ToDto());
    }

    /// <summary>Explicitly recalculates and replaces one user's saved result.</summary>
    [AuthorizeRoles]
    [HttpPost("users/{userId}/recalculate")]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> RecalculateResultAsync(string concertId, string userId,
        CancellationToken cancellationToken)
    {
        var result = await service.RecalculateAsync(concertId, userId, cancellationToken);
        return Ok(result.ToDto());
    }
    
    /// <summary>
    /// Returns the leaderboard for a specific concert, including each user's total points, correct songs, and exact positions.
    /// </summary>
    /// <param name="concertId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet]
    [OutputCache(PolicyName = CachePolicyNames.SetlistGameResultForConcertDynamic, Duration = CacheExpiration.Maximum, Tags = [CacheTags.SetlistGameResultsAll])]
    public async Task<ActionResult<SetlistGuessConcertLeaderboardDto>> GetLeaderboardForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        var leaderboardEntries = await service.GetLeaderboardForConcertAsync(concertId, cancellationToken)
            .OrderByDescending(entry => entry.TotalPoints)
            .ThenByDescending(entry => entry.CorrectPositionsCount)
            .ThenByDescending(entry => entry.CorrectSongsCount)
            .ToListAsync(cancellationToken);
        
        var usersList = await Task.WhenAll(leaderboardEntries.Select(entry => userService.GetUserById(entry.UserId, cancellationToken)));
        var usersById = usersList.ToDictionary(user => user.Id, user => user.ToPublicDto());
        
        var entryDtos = leaderboardEntries.Select(entry => new SetlistGuessConcertLeaderboardEntryDto
        {
            User = usersById[entry.UserId],
            TotalPoints = entry.TotalPoints,
            CorrectSongs = entry.CorrectSongsCount,
            ExactPositions = entry.CorrectPositionsCount
        }).ToList();
        
        var leaderboardDto = new SetlistGuessConcertLeaderboardDto
        {
            ConcertId = concertId,
            Users = entryDtos
        };
        
        return Ok(leaderboardDto);
    }
    
    /// <summary>
    /// Triggers the calculation of setlist game results for a specific concert.
    /// This endpoint is intended for administrative use and requires appropriate authorization.
    /// </summary>
    /// <param name="concertId">The ID of the concert for which to calculate setlist game results.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>An AcceptedResult indicating that the calculation has been triggered.</returns>
    [HttpPost]
    [AuthorizeRoles]
    public async Task<IActionResult> TriggerCalculationForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null)
            return Unauthorized();
        
        // Trigger the SetlistGameResultCalculationJob for the specified concert
        var scheduler = await schedulerFactory.GetScheduler(cancellationToken);

        var jobKey = new JobKey(
            SetlistGameResultCalculationJob.JobName,
            "LPshows");
        
        UserBo? user;
        try
        {
            user = await userService.GetUserById(userId, cancellationToken);
        }
        catch (UserNotFoundException exception)
        {
            Log.UserHasNoValidProfile(logger, userId, exception);
            return Unauthorized(exception.Message);
        }

        var data = new CalculateSetlistGameResultJobParams(concertId, userId, user.Username);

        await scheduler.TriggerJob(jobKey, data, cancellationToken);
        
        return Accepted();
    }
}
