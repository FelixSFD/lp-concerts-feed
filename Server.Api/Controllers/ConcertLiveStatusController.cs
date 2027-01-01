using Common.Contracts.Generated.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using Server.Api.Auth;
using Service.Tours;

namespace Server.Api.Controllers;

/// <summary>Reads and manually maintains a concert's explicitly reported live status.</summary>
[ApiController]
[Route("v3/concerts/{concertId}/live-status")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConcertLiveStatusController(ConcertLiveStatusService service) : ControllerBase
{
    /// <summary>Returns the current reported status, if one exists.</summary>
    [HttpGet]
    public async Task<ActionResult<ConcertLiveStatusDto>> Get(string concertId, CancellationToken cancellationToken)
    {
        var status = await service.GetAsync(concertId, cancellationToken);
        return status is null ? NotFound() : Ok(status.ToDto());
    }

    /// <summary>Replaces the current status using optimistic revision checking.</summary>
    [HttpPut]
    //[AuthorizeRoles(RoleNames.ManageSetlists)]
    public async Task<ActionResult<ConcertLiveStatusDto>> Put(string concertId,
        [FromBody] UpdateConcertLiveStatusDto request, CancellationToken cancellationToken)
    {
        if (request.Revision < 0 || !Enum.IsDefined(request.Status))
            return BadRequest();
        try
        {
            var status = await service.UpdateAsync(request.ToBo(concertId), cancellationToken);
            return Ok(status.ToDto());
        }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 }) { return Conflict(); }
    }

}
