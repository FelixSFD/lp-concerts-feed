using Common.Contracts.Generated.Models;
using Common.Server.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Auth;
using Server.Api.Cache;
using Service.Setlists;
using Service.Setlists.SetlistGuessing.Scoring;

namespace Server.Api.Controllers;

/// <summary>Manages private setlist guesses and their evaluation setlist.</summary>
[ApiController]
[Route("v3/concerts/{concertId}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SetlistGuessesController(SetlistGuessService service, SetlistService setlistService, ScoreCalculator scoreCalculator) : ControllerBase
{
    /// <summary>Returns the authenticated user's guess.</summary>
    [Authorize]
    [HttpGet("setlist-guess/me")]
    public async Task<ActionResult<SetlistGuessResponseDto>> GetMySetlistGuess(string concertId, CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        var guess = await service.GetAsync(concertId, userId, cancellationToken);
        return guess is null ? NotFound() : Ok(guess.ToDto());
    }

    /// <summary>Creates or replaces the authenticated user's guess while the concert is planned.</summary>
    [Authorize]
    [HttpPut("setlist-guess/me")]
    public async Task<ActionResult<SetlistGuessResponseDto>> PutMySetlistGuess(string concertId,
        [FromBody] SetlistGuessRequestDto request, CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        if (request.Entries is null || request.Entries.Any(item =>
                item is null || !Enum.IsDefined(item.Type) ||
                (item.Type == SetlistGuessItemTypeDto.Empty
                    ? item.Id is not null
                    : item.Id is null or < 1 or > uint.MaxValue)))
            return BadRequest();
        var items = request.Entries.Select(item => item!.ToBo()).ToArray();
        var (guess, created) = await service.ReplaceAsync(concertId, userId, items, cancellationToken);
        var response = guess.ToDto();
        return created ? CreatedAtAction(nameof(GetMySetlistGuess), new { concertId }, response) : Ok(response);
    }

    /// <summary>Withdraws the authenticated user's guess while the concert is planned.</summary>
    [Authorize]
    [HttpDelete("setlist-guess/me")]
    public async Task<IActionResult> DeleteMySetlistGuess(string concertId, CancellationToken cancellationToken)
    {
        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        return await service.DeleteAsync(concertId, userId, cancellationToken) ? NoContent() : NotFound();
    }

    /// <summary>Returns the setlist designated for evaluating this concert.</summary>
    [HttpGet("evaluation-setlist")]
    public async Task<ActionResult<EvaluationSetlistResponseDto>> GetEvaluationSetlist(string concertId, CancellationToken cancellationToken)
    {
        var setlistId = await service.GetEvaluationSetlistAsync(concertId, cancellationToken);
        return setlistId is null ? NotFound() : Ok(new EvaluationSetlistResponseDto { SetlistId = setlistId.Value });
    }

    /// <summary>Designates or replaces the evaluation setlist for this concert.</summary>
    [AuthorizeRoles(RoleNames.ManageSetlists)]
    [HttpPut("evaluation-setlist")]
    [ClearCache(Tags = [CacheTags.SetlistsAll, CacheTags.ConcertsAll])]
    public async Task<IActionResult> PutEvaluationSetlist(string concertId, [FromBody] EvaluationSetlistRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.SetlistId is < 1 or > uint.MaxValue) return BadRequest();
        return await service.SetEvaluationSetlistAsync(concertId, (uint)request.SetlistId, cancellationToken)
            ? NoContent() : NotFound();
    }

    /// <summary>Clears the concert's evaluation setlist designation.</summary>
    [AuthorizeRoles(RoleNames.ManageSetlists)]
    [HttpDelete("evaluation-setlist")]
    [ClearCache(Tags = [CacheTags.SetlistsAll, CacheTags.ConcertsAll])]
    public async Task<IActionResult> DeleteEvaluationSetlist(string concertId, CancellationToken cancellationToken) =>
        await service.DeleteEvaluationSetlistAsync(concertId, cancellationToken) ? NoContent() : NotFound();

    /// <summary>Returns the authenticated user's live score for this concert.</summary>
    [Authorize]
    [HttpGet("setlist-guess/me/live-result")]
    public async Task<ActionResult<SetlistGuessLiveResultDto>> GetCurrentUsersLiveScore(string concertId,
        CancellationToken cancellationToken)
    {
        var evaluationSetlistId = await service.GetEvaluationSetlistAsync(concertId, cancellationToken);
        if (evaluationSetlistId is null)
            return NotFound("No evaluation setlist has been designated for this concert.");
        
        var userId = HttpContext.GetUserId();
        if (userId is null) 
            return Unauthorized();
        
        var guess = await service.GetAsync(concertId, userId, cancellationToken);
        if (guess is null)
            return NotFound("You have not submitted a setlist guess for this concert.");
        
        var evaluationSetlist = await setlistService.GetCompleteSetlist(evaluationSetlistId.Value);
        if (evaluationSetlist is null)
            return NotFound("The designated evaluation setlist could not be found.");
        
        var score = scoreCalculator.CalculateScore(guess, evaluationSetlist);
        return Ok(score.ToDto());
    }
}
