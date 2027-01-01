using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using LPCalendar.DataStructure.Tours;
using Xunit;

namespace Service.PushNotifications.Tests;

public class ApnsBroadcastClientTests
{
    [Theory]
    [InlineData(true, "api-manage-broadcast.sandbox.push.apple.com", 2195, "api-broadcast.sandbox.push.apple.com")]
    [InlineData(false, "api-manage-broadcast.push.apple.com", 2196, "api-broadcast.push.apple.com")]
    public async Task ChannelLifecycle_UsesBroadcastEndpointsAndActivityPayload(bool sandbox,
        string managementHost, int managementPort, string broadcastHost)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        using var client = new ApnsBroadcastClient(http, key.ExportPkcs8PrivateKeyPem(), "key", "team", "org.example.app", sandbox);
        var timestamp = DateTimeOffset.FromUnixTimeSeconds(1800000000);

        var channel = await client.CreateChannelAsync();
        await client.SendAsync(channel, new ConcertLiveStatusBo
        {
            ConcertId = "concert", Status = ConcertLivePhaseBo.Running, CurrentSongTitle = "Song",
            CurrentSongCount = 3, ExpectedSongCount = 20
        }, timestamp);
        await client.DeleteChannelAsync(channel);

        Assert.Equal("dGVzdA==", channel);
        Assert.Equal(3, handler.Requests.Count);
        var create = handler.Requests[0];
        Assert.Equal(HttpMethod.Post, create.Method);
        Assert.Equal(managementHost, create.Uri.Host);
        Assert.Equal(managementPort, create.Uri.Port);
        Assert.Equal("/1/apps/org.example.app/channels", create.Uri.AbsolutePath);
        Assert.Equal(HttpVersion.Version20, create.Version);
        Assert.Equal(HttpVersionPolicy.RequestVersionExact, create.VersionPolicy);
        using var createBody = JsonDocument.Parse(create.Body!);
        Assert.Equal(1, createBody.RootElement.GetProperty("message-storage-policy").GetInt32());
        Assert.Equal("LiveActivity", createBody.RootElement.GetProperty("push-type").GetString());

        var broadcast = handler.Requests[1];
        Assert.Equal(broadcastHost, broadcast.Uri.Host);
        Assert.Equal("/4/broadcasts/apps/org.example.app", broadcast.Uri.AbsolutePath);
        Assert.Equal(channel, broadcast.ChannelId);
        Assert.Equal("liveactivity", broadcast.PushType);
        Assert.Equal("5", broadcast.Priority);
        Assert.Equal(timestamp.AddMinutes(15).ToUnixTimeSeconds().ToString(), broadcast.Expiration);
        Assert.Equal(create.Token, broadcast.Token);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(create.Token);
        Assert.Equal("team", jwt.Issuer);
        Assert.Equal("key", jwt.Header.Kid);
        Assert.False(jwt.Header.ContainsKey("typ"));
        using var body = JsonDocument.Parse(broadcast.Body!);
        var aps = body.RootElement.GetProperty("aps");
        Assert.Equal("update", aps.GetProperty("event").GetString());
        Assert.Equal(timestamp.ToUnixTimeSeconds(), aps.GetProperty("timestamp").GetInt64());
        var state = aps.GetProperty("content-state");
        Assert.Equal("concert", state.GetProperty("concertId").GetString());
        Assert.Equal("running", state.GetProperty("status").GetString());
        Assert.Equal("Song", state.GetProperty("currentSongTitle").GetString());
        Assert.Equal(3, state.GetProperty("currentSongCount").GetInt32());
        Assert.Equal(20, state.GetProperty("expectedSongCount").GetInt32());

        var delete = handler.Requests[2];
        Assert.Equal(HttpMethod.Delete, delete.Method);
        Assert.Equal(managementHost, delete.Uri.Host);
        Assert.Equal(channel, delete.ChannelId);
    }

    [Theory]
    [InlineData(ConcertLivePhaseBo.Finished, "finished")]
    [InlineData(ConcertLivePhaseBo.Cancelled, "cancelled")]
    public async Task Send_TerminalPhaseProducesEndEvent(ConcertLivePhaseBo phase, string expected)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        using var client = new ApnsBroadcastClient(http, key.ExportPkcs8PrivateKeyPem(), "key", "team", "app", false);

        await client.SendAsync("dGVzdA==", new ConcertLiveStatusBo { ConcertId = "concert", Status = phase }, DateTimeOffset.UtcNow);
        using var body = JsonDocument.Parse(handler.Requests.Single().Body!);
        Assert.Equal("end", body.RootElement.GetProperty("aps").GetProperty("event").GetString());
        Assert.Equal(expected, body.RootElement.GetProperty("aps").GetProperty("content-state").GetProperty("status").GetString());
    }

    private sealed record CapturedRequest(HttpMethod Method, Uri Uri, Version Version, HttpVersionPolicy VersionPolicy,
        string Token, string? ChannelId, string? PushType, string? Priority, string? Expiration, string? Body);

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.Single() : null;
            Requests.Add(new CapturedRequest(request.Method, request.RequestUri!, request.Version, request.VersionPolicy,
                request.Headers.Authorization!.Parameter!, Header("apns-channel-id"), Header("apns-push-type"),
                Header("apns-priority"), Header("apns-expiration"),
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
            var response = new HttpResponseMessage(request.Method == HttpMethod.Delete ? HttpStatusCode.NoContent :
                request.RequestUri!.Host.StartsWith("api-manage", StringComparison.Ordinal) ? HttpStatusCode.Created : HttpStatusCode.OK);
            if (response.StatusCode == HttpStatusCode.Created) response.Headers.Add("apns-channel-id", "dGVzdA==");
            return response;
        }
    }
}
