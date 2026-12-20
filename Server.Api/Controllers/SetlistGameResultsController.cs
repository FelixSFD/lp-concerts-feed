using Common.Contracts.Generated.Models;
using Common.Server.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Auth;
using Service.Setlists;

namespace Server.Api.Controllers;

/// <summary>Reads saved results and lets administrators explicitly recalculate them.</summary>
[ApiController]
[Route("v3/concerts/{concertId}/setlist-guesses")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SetlistGameResultsController(SetlistGameResultService service) : ControllerBase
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
}
