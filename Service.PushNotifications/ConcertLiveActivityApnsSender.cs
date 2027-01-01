using dotAPNS;
using LPCalendar.DataStructure.Tours;

namespace Service.PushNotifications;

/// <summary>Token-authenticated APNs transport for concert Live Activity updates.</summary>
/// <remarks>
/// Keep one instance per configured application so APNs provider tokens and HTTP connections
/// are reused. The caller must serialize sends per activity and supply ordered timestamps.
/// </remarks>
public sealed class ConcertLiveActivityApnsSender : ILiveActivityApnsSender
{
    private readonly ApnsClient _client;

    /// <summary>Creates production and sandbox clients using an APNs authentication key.</summary>
    /// <param name="httpClient">Reusable HTTP client supporting HTTP/2.</param>
    /// <param name="options">APNs key path or content, key ID, team ID and application bundle ID.</param>
    public ConcertLiveActivityApnsSender(HttpClient httpClient, ApnsJwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        _client = ApnsClient.CreateUsingJwt(httpClient, options);
    }

    /// <summary>Sends the supplied snapshot to an ActivityKit push token.</summary>
    /// <remarks>
    /// Finished and cancelled snapshots end the activity. The APNs response is returned
    /// to the caller, which must handle invalid tokens and retry transient failures.
    /// </remarks>
    public Task<ApnsResponse> SendAsync(string activityToken, ConcertLiveStatusBo status,
        DateTimeOffset timestamp, bool sandbox, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(status);
        if (string.IsNullOrEmpty(activityToken) || activityToken.Length > 512 || activityToken.Length % 2 != 0 ||
            !activityToken.All(Uri.IsHexDigit))
            throw new ArgumentException("The activity token must be a hexadecimal APNs token.", nameof(activityToken));

        var phase = status.Status switch
        {
            ConcertLivePhaseBo.Planned => "planned",
            ConcertLivePhaseBo.Running => "running",
            ConcertLivePhaseBo.Paused => "paused",
            ConcertLivePhaseBo.Finished => "finished",
            ConcertLivePhaseBo.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(status), "Unknown concert live phase.")
        };
        var contentState = new Dictionary<string, object?>
        {
            ["concertId"] = status.ConcertId,
            ["currentSongTitle"] = status.CurrentSongTitle,
            ["currentSongCount"] = status.CurrentSongCount,
            ["expectedSongCount"] = status.ExpectedSongCount,
            ["status"] = phase
        };
        var push = new ApplePush(ApplePushType.LiveActivity)
            .AddToken(activityToken)
            .SetPriority(5)
            .AddExpiration(timestamp.AddMinutes(15))
            .AddCustomProperty("timestamp", timestamp.ToUnixTimeSeconds(), true)
            .AddCustomProperty("event", status.Status is ConcertLivePhaseBo.Finished or ConcertLivePhaseBo.Cancelled ? "end" : "update", true)
            .AddCustomProperty("content-state", contentState, true);

        if (sandbox)
            push.SendToDevelopmentServer();
        return _client.SendAsync(push, cancellationToken);
    }
}




