using Database.Tours.Repositories;
using dotAPNS;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications;

/// <summary>Configuration for the optional ActivityKit push service.</summary>
public sealed class ConcertLiveActivityOptions
{
    /// <summary>Whether registration and delivery are enabled.</summary>
    public bool Enabled { get; set; }
    /// <summary>Path to the APNs authentication key in PKCS#8 PEM format.</summary>
    public string? KeyPath { get; set; }
    /// <summary>Apple APNs key identifier.</summary>
    public string? KeyId { get; set; }
    /// <summary>Apple developer team identifier.</summary>
    public string? TeamId { get; set; }
    /// <summary>Application bundle identifier, without the Live Activity topic suffix.</summary>
    public string? BundleId { get; set; }
}

/// <summary>Dependency registration for ActivityKit push processing.</summary>
public static class ConcertLiveActivityHosting
{
    /// <summary>Registers ActivityKit persistence and, when enabled, its delivery worker.</summary>
    public static IServiceCollection AddConcertLiveActivities(this IServiceCollection services, ConcertLiveActivityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        services.AddSingleton(options);
        services.AddScoped<IConcertLiveActivityRegistrationRepository, SqlConcertLiveActivityRegistrationRepository>();
        services.AddScoped<ConcertLiveActivityRegistrationService>();
        if (!options.Enabled) return services;
        if (string.IsNullOrWhiteSpace(options.KeyPath) || string.IsNullOrWhiteSpace(options.KeyId) ||
            string.IsNullOrWhiteSpace(options.TeamId) || string.IsNullOrWhiteSpace(options.BundleId))
            throw new InvalidOperationException("Live Activity APNs key path, key ID, team ID and bundle ID are required.");

        services.AddSingleton<LiveActivityHttpClient>();
        services.AddSingleton<ILiveActivityApnsSender>(sp => new ConcertLiveActivityApnsSender(
            sp.GetRequiredService<LiveActivityHttpClient>().Client, new ApnsJwtOptions
            {
                CertFilePath = options.KeyPath, KeyId = options.KeyId, TeamId = options.TeamId, BundleId = options.BundleId
            }));
        services.AddScoped<ConcertLiveActivityDispatcher>();
        services.AddHostedService(sp =>
        {
            // Resolve the sender at startup so an unreadable or invalid APNs key fails fast.
            _ = sp.GetRequiredService<ILiveActivityApnsSender>();
            return new ConcertLiveActivityWorker(sp.GetRequiredService<IServiceScopeFactory>(),
                sp.GetRequiredService<ILogger<ConcertLiveActivityWorker>>());
        });
        return services;
    }

    private sealed class LiveActivityHttpClient : IDisposable
    {
        public HttpClient Client { get; } = new();
        public void Dispose() => Client.Dispose();
    }
}

internal sealed class ConcertLiveActivityWorker(IServiceScopeFactory scopeFactory, ILogger<ConcertLiveActivityWorker> logger) : BackgroundService
{
    private const int ParallelBatches = 8;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.WhenAll(Enumerable.Range(0, ParallelBatches).Select(_ => ProcessBatchAsync(stoppingToken)));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Exception messages can contain APNs tokens; log only the type.
                Log.LiveActivityWorkerFailed(logger, ex.GetType().Name);
            }

            try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        // EF contexts are not thread-safe; each batch needs an independent scope.
        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ConcertLiveActivityDispatcher>().ProcessBatchAsync(cancellationToken);
    }
}


