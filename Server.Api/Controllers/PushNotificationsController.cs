using Common.Contracts.Generated.Models;
using Common.Database.DataObjects;
using Common.Server.Auth;
using Database.Users.DataObjects;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Auth;
using Service.PushNotifications;

namespace Server.Api.Controllers;

/// <summary>Manages device registrations for push notifications.</summary>
[ApiController]
[Route("v3/notifications/push")]
[OptionalBearerAuthentication]
[HttpLogging(
    HttpLoggingFields.RequestMethod |
    HttpLoggingFields.RequestPath |
    HttpLoggingFields.ResponseStatusCode
    )]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PushNotificationsController(PushEndpointService service) : ControllerBase
{
    /// <summary>Registers or updates a device for push notifications.</summary>
    /// <param name="request">Device token, optional user ID and notification preferences.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>No content when the endpoint has been registered.</returns>
    [HttpPut("endpoint")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RegisterPushEndpoint([FromBody] RegisterPushEndpointRequestDto request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceToken) || request.DeviceToken.Length > DeviceTokenDo.DeviceTokenMaxLength ||
            (request.UserId is not null && (string.IsNullOrWhiteSpace(request.UserId) || request.UserId.Length > DataConstants.UserIdLength)) ||
            request.ReceiveConcertReminders is null || request.ReceiveMainStageTimeUpdates is null ||
            request.ReceiveSetlistSongPremiereAlerts is null ||
            !ValidStatuses(request.ConcertRemindersStatus) || !ValidStatuses(request.MainStageTimeUpdatesStatus))
            return BadRequest();

        if (request.UserId is not null)
        {
            var userId = HttpContext.GetUserId();
            if (userId is null) return Unauthorized();
            if (!string.Equals(request.UserId, userId, StringComparison.Ordinal)) return Forbid();
        }

        await service.RegisterAsync(request, cancellationToken);
        return NoContent();
    }

    private static bool ValidStatuses<T>(IEnumerable<T>? statuses) where T : struct, Enum =>
        statuses == null || statuses.All(Enum.IsDefined);
}

