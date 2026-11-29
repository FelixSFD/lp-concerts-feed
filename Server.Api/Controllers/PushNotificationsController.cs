using Common.Contracts.Generated.Models;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Services;

namespace Server.Api.Controllers;

/// <summary>Manages device registrations for push notifications.</summary>
[ApiController]
[Route("v3/notifications/push")]
[HttpLogging(HttpLoggingFields.None)]
public class PushNotificationsController(PushEndpointService service) : ControllerBase
{
    /// <summary>Registers or updates a device for push notifications.</summary>
    /// <param name="request">Device token, optional user ID and notification preferences.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>No content when the endpoint has been registered.</returns>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RegisterPushEndpoint([FromBody] RegisterPushEndpointRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceToken) ||
            request.ReceiveConcertReminders is null || request.ReceiveMainStageTimeUpdates is null ||
            request.ReceiveSetlistSongPremiereAlerts is null ||
            !ValidStatuses(request.ConcertRemindersStatus) || !ValidStatuses(request.MainStageTimeUpdatesStatus))
            return BadRequest();

        await service.RegisterAsync(request, cancellationToken);
        return NoContent();
    }

    private static bool ValidStatuses(IEnumerable<string?>? statuses) => statuses == null || statuses.All(status =>
        string.IsNullOrEmpty(status) || status is "None" or "Bookmarked" or "Attending");
}

