using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using LPCalendar.DataStructure.Tours;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Service.PushNotifications;

/// <summary>APNs channel management and broadcast transport for one application and environment.</summary>
internal sealed class ApnsBroadcastClient : IDisposable, IApnsBroadcastClient
{
    private readonly HttpClient _http;
    private readonly ECDsa _key;
    private readonly SigningCredentials _credentials;
    private readonly TimeProvider _clock;
    private readonly string _teamId;
    private readonly Uri _managementUri;
    private readonly Uri _broadcastUri;
    private readonly object _tokenLock = new();
    private readonly ILogger<ApnsBroadcastClient> _logger;
    private string? _providerToken;
    private DateTimeOffset _tokenCreatedAt;

    public ApnsBroadcastClient(HttpClient http, string privateKeyPem, string keyId, string teamId,
        string bundleId, bool sandbox, ILogger<ApnsBroadcastClient> logger, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(privateKeyPem);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(teamId);
        ArgumentException.ThrowIfNullOrWhiteSpace(bundleId);
        _http = http;
        _teamId = teamId;
        _clock = clock ?? TimeProvider.System;
        _logger = logger;
        
        var bundle = Uri.EscapeDataString(bundleId);
        _managementUri = new Uri($"https://api-manage-broadcast{(sandbox ? ".sandbox" : "")}.push.apple.com:{(sandbox ? 2195 : 2196)}/1/apps/{bundle}/channels");
        _broadcastUri = new Uri($"https://api-broadcast{(sandbox ? ".sandbox" : "")}.push.apple.com/4/broadcasts/apps/{bundle}");
        _key = ECDsa.Create();
        try { _key.ImportFromPem(privateKeyPem); }
        catch { _key.Dispose(); throw; }
        _credentials = new SigningCredentials(new ECDsaSecurityKey(_key) { KeyId = keyId }, SecurityAlgorithms.EcdsaSha256);
    }

    /// <summary>Creates a channel retaining the most recent deferred message.</summary>
    public async Task<string> CreateChannelAsync(CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, _managementUri);
        request.Content = JsonContent.Create(new Dictionary<string, object>
        {
            ["message-storage-policy"] = 1,
            ["push-type"] = "LiveActivity"
        });
        using var response = await _http.SendAsync(request, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Failed to create APNs channel: {StatusCode} {ResponseText}", response.StatusCode, responseText);
            response.EnsureSuccessStatusCode();
        }
        
        if (response.StatusCode != HttpStatusCode.Created ||
            !response.Headers.TryGetValues("apns-channel-id", out var values) ||
            values.SingleOrDefault() is not { Length: > 0 } channelId)
            throw new InvalidOperationException("APNs did not return a channel identifier.");
        return channelId;
    }

    /// <summary>Sends a Live Activity snapshot to all subscribers of a channel.</summary>
    public async Task SendAsync(string channelId, ConcertLiveStatusBo status, DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelId);
        ArgumentNullException.ThrowIfNull(status);
        var phase = status.Status switch
        {
            ConcertLivePhaseBo.Planned => "planned",
            ConcertLivePhaseBo.Running => "running",
            ConcertLivePhaseBo.Paused => "paused",
            ConcertLivePhaseBo.Finished => "finished",
            ConcertLivePhaseBo.Cancelled => "cancelled",
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        using var request = CreateRequest(HttpMethod.Post, _broadcastUri);
        request.Headers.Add("apns-channel-id", channelId);
        request.Headers.Add("apns-push-type", "liveactivity");
        request.Headers.Add("apns-priority", "5");
        request.Headers.Add("apns-expiration", timestamp.AddMinutes(15).ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Content = JsonContent.Create(new Dictionary<string, object>
        {
            ["aps"] = new Dictionary<string, object>
            {
                ["timestamp"] = timestamp.ToUnixTimeSeconds(),
                ["event"] = status.Status is ConcertLivePhaseBo.Finished or ConcertLivePhaseBo.Cancelled ? "end" : "update",
                ["content-state"] = new Dictionary<string, object?>
                {
                    ["concertId"] = status.ConcertId,
                    ["status"] = phase,
                    ["currentSongTitle"] = status.CurrentSongTitle,
                    ["currentSongCount"] = status.CurrentSongCount,
                    ["expectedSongCount"] = status.ExpectedSongCount
                }
            }
        });
        using var response = await _http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Deletes a channel after its final update has been accepted by APNs.</summary>
    public async Task DeleteChannelAsync(string channelId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(channelId);
        using var request = CreateRequest(HttpMethod.Delete, _managementUri);
        request.Headers.Add("apns-channel-id", channelId);
        using var response = await _http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return;
        response.EnsureSuccessStatusCode();
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, Uri uri)
    {
        var request = new HttpRequestMessage(method, uri)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", GetProviderToken());
        return request;
    }

    private string GetProviderToken()
    {
        lock (_tokenLock)
        {
            var now = _clock.GetUtcNow();
            if (_providerToken is not null && now >= _tokenCreatedAt && now - _tokenCreatedAt < TimeSpan.FromMinutes(50))
                return _providerToken;
            var header = new JwtHeader(_credentials);
            header.Remove("typ");
            var payload = new JwtPayload { ["iss"] = _teamId, ["iat"] = now.ToUnixTimeSeconds() };
            _providerToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(header, payload));
            _tokenCreatedAt = now;
            return _providerToken;
        }
    }

    public void Dispose() => _key.Dispose();
}
