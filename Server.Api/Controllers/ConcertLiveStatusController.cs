using Database.Tours.DataObjects;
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
    public async Task<ActionResult<ConcertLiveStatusResponse>> Get(string concertId, CancellationToken cancellationToken)
    {
        var status = await service.GetAsync(concertId, cancellationToken);
        return status is null ? NotFound() : Ok(ToResponse(status));
    }

    /// <summary>Replaces the current status using optimistic revision checking.</summary>
    [HttpPut]
    [AuthorizeRoles(RoleNames.ManageSetlists)]
    public async Task<ActionResult<ConcertLiveStatusResponse>> Put(string concertId,
        [FromBody] UpdateConcertLiveStatusRequest request, CancellationToken cancellationToken)
    {
        if (request.Revision is null || request.Revision < 0 || request.Status is null ||
            !Enum.TryParse<ConcertLivePhase>(request.Status, true, out var phase) ||
            !Enum.IsDefined(phase) || !string.Equals(request.Status, phase.ToString(), StringComparison.OrdinalIgnoreCase))
            return BadRequest();
        try
        {
            var status = await service.UpdateAsync(new ConcertLiveStatusDo
            {
                ConcertId = concertId,
                Revision = request.Revision.Value,
                Status = phase,
                CurrentSongTitle = request.CurrentSongTitle,
                CurrentSongCount = request.CurrentSongCount,
                ExpectedSongCount = request.ExpectedSongCount
            }, cancellationToken);
            return Ok(ToResponse(status));
        }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 }) { return Conflict(); }
    }

    private static ConcertLiveStatusResponse ToResponse(ConcertLiveStatusDo status) => new()
    {
        ConcertId = status.ConcertId, Revision = status.Revision, Status = status.Status.ToString().ToLowerInvariant(),
        CurrentSongTitle = status.CurrentSongTitle, CurrentSongCount = status.CurrentSongCount,
        ExpectedSongCount = status.ExpectedSongCount, UpdatedAt = status.UpdatedAt
    };
}

/// <summary>Reported status and previously observed revision; use revision zero for creation.</summary>
public sealed class UpdateConcertLiveStatusRequest
{
    /// <summary>The previously observed revision, or zero when creating the status.</summary>
    public long? Revision { get; set; }
    /// <summary>One of planned, running, paused, finished or cancelled.</summary>
    public string? Status { get; set; }
    /// <summary>Current song title, or null if unknown.</summary>
    public string? CurrentSongTitle { get; set; }
    /// <summary>Number of songs played or playing, or null if unknown.</summary>
    public uint? CurrentSongCount { get; set; }
    /// <summary>Expected number of songs, or null if unknown.</summary>
    public uint? ExpectedSongCount { get; set; }
}

/// <summary>Current concert status and concurrency revision.</summary>
public sealed class ConcertLiveStatusResponse
{
    /// <summary>Concert identifier.</summary>
    public required string ConcertId { get; set; }
    /// <summary>Current revision.</summary>
    public long Revision { get; set; }
    /// <summary>Current phase.</summary>
    public required string Status { get; set; }
    /// <summary>Current song title, if known.</summary>
    public string? CurrentSongTitle { get; set; }
    /// <summary>Current song count, if known.</summary>
    public uint? CurrentSongCount { get; set; }
    /// <summary>Estimated total song count, if known.</summary>
    public uint? ExpectedSongCount { get; set; }
    /// <summary>Time of the status revision.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

