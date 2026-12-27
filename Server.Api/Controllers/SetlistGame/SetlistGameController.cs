using Common.Contracts.Generated.Models;
using Microsoft.AspNetCore.Mvc;
using Service.Setlists;
using Service.Tours;

namespace Server.Api.Controllers.SetlistGame;

/// <summary>
/// General controller for the setlist guessing game
/// </summary>
[ApiController]
[Route("v3/setlist-game")]
public class SetlistGameController(SetlistGameResultService gameResultService, SetlistGuessService setlistGuessService, ConcertService concertService, TimeProvider timeProvider) : ControllerBase
{
    /// <summary>
    /// Returns the status of the setlist guessing game, including the next concert and the deadline for submitting guesses.
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet("status")]
    public async Task<ActionResult<SetlistGameStatusDto>> GetSetlistGameStatusAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var nextConcert = await concertService.GetNextConcert(cancellationToken);
        var nextDeadline = nextConcert is null ? null : setlistGuessService.GetDeadlineForStartTime(nextConcert?.MainStageTime ?? nextConcert!.PostedStartTime);
        
        SetlistGameStatusDto.StatusEnum status;
        if (nextConcert is null)
        {
            status = SetlistGameStatusDto.StatusEnum.NoUpcomingConcert;
        }
        else if (nextDeadline > now)
        {
            status = SetlistGameStatusDto.StatusEnum.GuessesOpen;
        }
        else if (nextDeadline <= now)
        {
            status = SetlistGameStatusDto.StatusEnum.GuessesClosed;
        }
        else
        {
            // TODO: maybe check if results are available? Need Quartz 4.11 for that, which doesn't seem to be released yet.
            status = SetlistGameStatusDto.StatusEnum.GuessesClosed;
        }
        
        var result = new SetlistGameStatusDto
        {
            Status = status,
            NextConcert = nextConcert?.ToDto(),
            Deadline = nextDeadline
        };
        
        return Ok(result);
    }
}