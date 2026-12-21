using Common.Contracts.Generated.Models;
using Common.Server.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Quartz;
using Server.Api.Auth;
using Service.Setlists;
using Service.Setlists.Data;

namespace Server.Api.Controllers;

/// <summary>Reads saved results and lets administrators explicitly recalculate them.</summary>
[ApiController]
[Route("v3/concerts/{concertId}/setlist-guesses")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SetlistGameResultsController(SetlistGameResultService service, ISchedulerFactory schedulerFactory) : ControllerBase
{
    /// <summary>Returns the authenticated user's saved result, if one exists.</summary>
    [Authorize]
    [HttpGet("results/users/me")]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> GetMyResult(string concertId,
        CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        var result = await service.GetSavedScoreAsync(concertId, userId, cancellationToken);
        return result is null ? NotFound() : Ok(result.ToDto());
    }

    /// <summary>Explicitly recalculates and replaces one user's saved result.</summary>
    [AuthorizeRoles]
    [HttpPost("results/users/{userId}/recalculate")]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> RecalculateResult(string concertId, string userId,
        CancellationToken cancellationToken)
    {
        var result = await service.RecalculateAsync(concertId, userId, cancellationToken);
        return Ok(result.ToDto());
    }
    
    /// <summary>
    /// Triggers the calculation of setlist game results for a specific concert.
    /// This endpoint is intended for administrative use and requires appropriate authorization.
    /// </summary>
    /// <param name="concertId">The ID of the concert for which to calculate setlist game results.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>An AcceptedResult indicating that the calculation has been triggered.</returns>
    [HttpPost("results")]
    [AuthorizeRoles]
    public async Task<AcceptedResult> TriggerCalculationForConcertAsync(string concertId, CancellationToken cancellationToken)
    {
        // Trigger the SetlistGameResultCalculationJob for the specified concert
        var scheduler = await schedulerFactory.GetScheduler(cancellationToken);

        var jobKey = new JobKey(
            "CalculateSetlistGameResults",
            "LPshows");
        
        var data = new CalculateSetlistGameResultJobParams(concertId, HttpContext.GetUserId() ?? "unknown", "TODO");

        await scheduler.TriggerJob(jobKey, data, cancellationToken);
        
        return Accepted();
    }
}
