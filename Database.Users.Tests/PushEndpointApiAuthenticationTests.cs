using System.Net;
using System.Net.Http.Json;
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Server.Api.Controllers;
using Service.PushNotifications;

namespace Database.Users.Tests;

/// <summary>HTTP tests for optional authentication of push registrations.</summary>
public class PushEndpointApiAuthenticationTests
{
    /// <summary>Anonymous devices are allowed, while supplied owners must match valid credentials.</summary>
    [Fact]
    public async Task Registration_ValidatesOptionalOwnerAndCredentials()
    {
        var repository = Substitute.For<IDeviceTokenRepository>();
        repository.TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>()).Returns(true);
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var httpLogs = new HttpLogCollector();
        builder.Logging.AddProvider(httpLogs);
        builder.Services.AddHttpLogging(options => options.LoggingFields = HttpLoggingFields.All);
        builder.Services.AddSingleton(repository);
        builder.Services.AddScoped<PushEndpointService>();
        var startTokens = Substitute.For<ILiveActivityStartTokenRepository>();
        builder.Services.AddSingleton(startTokens);
        builder.Services.AddScoped<LiveActivityStartTokenService>();
        builder.Services.AddAuthentication("Bearer").AddScheme<AuthenticationSchemeOptions, TestBearerHandler>("Bearer", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true)
            .AddApplicationPart(typeof(PushNotificationsController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseHttpLogging();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient();
        client.BaseAddress = new Uri(address);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync("/v3/notifications/push/endpoint", new { deviceToken = "secret-device-token" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send("owner", "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send("owner", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(null, "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send("other", "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send("OWNER", "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("invalid", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send("no-id", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send("owner", " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/v3/notifications/push/endpoint", new { deviceToken = new string('a', 513) })).StatusCode);
        await repository.Received(4).TryAddAsync(Arg.Any<DeviceTokenDo>(), Arg.Any<CancellationToken>());
        await repository.Received(3).TryAddAsync(Arg.Is<DeviceTokenDo>(d => d.UserId == null), Arg.Any<CancellationToken>());
        await repository.Received(1).TryAddAsync(Arg.Is<DeviceTokenDo>(d => d.UserId == "owner"), Arg.Any<CancellationToken>());

        Assert.Equal(HttpStatusCode.NoContent, (await SendStartToken("owner", "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SendStartToken(null, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendStartToken(null, "owner")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendStartToken("other", "owner")).StatusCode);
        startTokens.Received(2).Add(Arg.Any<LiveActivityStartTokenDo>());
        await client.GetAsync("/missing-route");
        Assert.NotEmpty(httpLogs.Messages);
        Assert.DoesNotContain(httpLogs.Messages, message => message.Contains("secret-device-token", StringComparison.Ordinal));
        return;

        async Task<HttpResponseMessage> Send(string? bearer, string? userId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, "/v3/notifications/push/endpoint");
            if (bearer is not null) request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
            request.Content = JsonContent.Create(new { deviceToken = "token", userId });
            return await client.SendAsync(request);
        }

        async Task<HttpResponseMessage> SendStartToken(string? bearer, string? userId)
        {
            using var request = new HttpRequestMessage(HttpMethod.Put, "/v3/notifications/push/live-activity/start-token");
            if (bearer is not null) request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
            request.Content = JsonContent.Create(new { deviceToken = "secret-device-token", userId });
            return await client.SendAsync(request);
        }
    }

    private sealed class HttpLogCollector : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => new CollectorLogger(
            categoryName == "Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware" ? Messages : null);
        public void Dispose() { }

        private sealed class CollectorLogger(ConcurrentQueue<string>? messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => messages is not null;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                messages?.Enqueue(formatter(state, exception));
        }
    }

    private sealed class TestBearerHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var authorization = Request.Headers.Authorization.ToString();
            if (authorization.Length == 0) return Task.FromResult(AuthenticateResult.NoResult());
            if (!authorization.StartsWith("Bearer ") || authorization == "Bearer invalid")
                return Task.FromResult(AuthenticateResult.Fail("Invalid token"));
            var token = authorization["Bearer ".Length..];
            var claims = token == "no-id" ? Array.Empty<Claim>() : [new Claim(ClaimTypes.NameIdentifier, token)];
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}



