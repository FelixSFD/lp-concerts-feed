using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using dotAPNS;
using LPCalendar.DataStructure.Tours;
using Xunit;

namespace Service.PushNotifications.Tests;

public class ConcertLiveActivityApnsSenderTests
{
    [Theory]
    [InlineData(false, ConcertLivePhaseBo.Running, "update", "running", "api.push.apple.com")]
    [InlineData(true, ConcertLivePhaseBo.Finished, "end", "finished", "api.sandbox.push.apple.com")]
    [InlineData(true, ConcertLivePhaseBo.Cancelled, "end", "cancelled", "api.sandbox.push.apple.com")]
    public async Task Send_WritesActivityKitHeadersAndPayload(bool sandbox, ConcertLivePhaseBo phase,
        string expectedEvent, string expectedPhase, string expectedHost)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        var sender = new ConcertLiveActivityApnsSender(http, new ApnsJwtOptions
        {
            CertContent = key.ExportPkcs8PrivateKeyPem(), KeyId = "key", TeamId = "team", BundleId = "org.example.app"
        });
        var timestamp = DateTimeOffset.FromUnixTimeSeconds(1800000000);

        var response = await sender.SendAsync("aabb1234", new ConcertLiveStatusBo
        {
            ConcertId = "concert", Status = phase, CurrentSongTitle = "Song", CurrentSongCount = 3, ExpectedSongCount = 20
        }, timestamp, sandbox);

        Assert.True(response.IsSuccessful);
        Assert.Equal(expectedHost, handler.Host);
        Assert.Equal(new Version(2, 0), handler.Version);
        Assert.Equal("org.example.app.push-type.liveactivity", handler.Topic);
        Assert.Equal("liveactivity", handler.PushType);
        Assert.Equal("5", handler.Priority);
        Assert.Equal(timestamp.AddMinutes(15).ToUnixTimeSeconds().ToString(), handler.Expiration);
        Assert.Equal("bearer", handler.AuthorizationScheme, ignoreCase: true);
        using var body = JsonDocument.Parse(handler.Body!);
        var aps = body.RootElement.GetProperty("aps");
        Assert.Equal(timestamp.ToUnixTimeSeconds(), aps.GetProperty("timestamp").GetInt64());
        Assert.Equal(expectedEvent, aps.GetProperty("event").GetString());
        var state = aps.GetProperty("content-state");
        Assert.Equal("concert", state.GetProperty("concertId").GetString());
        Assert.Equal("Song", state.GetProperty("currentSongTitle").GetString());
        Assert.Equal(3, state.GetProperty("currentSongCount").GetInt32());
        Assert.Equal(20, state.GetProperty("expectedSongCount").GetInt32());
        Assert.Equal(expectedPhase, state.GetProperty("status").GetString());
    }

    [Fact]
    public void Send_RejectsInvalidTokenBeforeMakingRequest()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        var sender = new ConcertLiveActivityApnsSender(http, new ApnsJwtOptions
        {
            CertContent = key.ExportPkcs8PrivateKeyPem(), KeyId = "key", TeamId = "team", BundleId = "org.example.app"
        });
        Assert.Throws<ArgumentException>(() =>
        {
            _ = sender.SendAsync("invalid/token", new ConcertLiveStatusBo { ConcertId = "concert" }, DateTimeOffset.UtcNow, false);
        });
        Assert.Null(handler.Host);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Host { get; private set; }
        public Version? Version { get; private set; }
        public string? Topic { get; private set; }
        public string? PushType { get; private set; }
        public string? Priority { get; private set; }
        public string? Expiration { get; private set; }
        public string? AuthorizationScheme { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Host = request.RequestUri!.Host;
            Version = request.Version;
            Topic = request.Headers.GetValues("apns-topic").Single();
            PushType = request.Headers.GetValues("apns-push-type").Single();
            Priority = request.Headers.GetValues("apns-priority").Single();
            Expiration = request.Headers.GetValues("apns-expiration").Single();
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}




