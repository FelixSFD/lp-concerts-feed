using Common.Contracts.Generated.Models;
using Common.Database.DataObjects;
using Common.Server.Auth;
using Database.Users.DataObjects;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Auth;
using Service.PushNotifications;
using Service.PushNotifications.DataStructure;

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
public class PushNotificationsController(PushEndpointService service, LiveActivityStartTokenService startTokenService) : ControllerBase
{
    /// <summary>Registers or updates a Live Activity push-to-start token.</summary>
    /// <param name="request">Token and optional user ID.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>No content when the token has been registered.</returns>
    [HttpPut("live-activity/start-token")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RegisterLiveActivityStartToken([FromBody] RegisterLiveActivityStartTokenRequestDto request, CancellationToken cancellationToken)
    {
        if (!ValidRegistration(request.DeviceToken, request.UserId))
            return BadRequest();

        if (AuthorizeOwner(request.UserId) is { } error)
            return error;

        await startTokenService.RegisterAsync(
            new LiveActivityStartTokenBo { Token = request.DeviceToken, UserId = request.UserId }, cancellationToken);
        return NoContent();
    }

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
        if (!ValidRegistration(request.DeviceToken, request.UserId) ||
            request.ReceiveConcertReminders is null || request.ReceiveMainStageTimeUpdates is null ||
            request.ReceiveSetlistSongPremiereAlerts is null ||
            !ValidStatuses(request.ConcertRemindersStatus) || !ValidStatuses(request.MainStageTimeUpdatesStatus))
            return BadRequest();

        if (AuthorizeOwner(request.UserId) is { } error)
            return error;

        await service.RegisterAsync(request, cancellationToken);
        return NoContent();
    }

    private static bool ValidRegistration(string? deviceToken, string? userId) =>
        !string.IsNullOrWhiteSpace(deviceToken) && deviceToken.Length <= DeviceTokenDo.DeviceTokenMaxLength &&
        (userId is null || (!string.IsNullOrWhiteSpace(userId) && userId.Length <= DataConstants.UserIdLength));

    /// <summary>Returns an error result if the caller may not register a device for the supplied user.</summary>
    private IActionResult? AuthorizeOwner(string? requestedUserId)
    {
        if (requestedUserId is null) return null;

        var userId = HttpContext.GetUserId();
        if (userId is null) return Unauthorized();
        return string.Equals(requestedUserId, userId, StringComparison.Ordinal) ? null : Forbid();
    }

    private static bool ValidStatuses<T>(IEnumerable<T>? statuses) where T : struct, Enum =>
        statuses == null || statuses.All(Enum.IsDefined);
}

