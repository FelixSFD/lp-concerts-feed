using dotAPNS;
using Microsoft.Extensions.DependencyInjection;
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
    /// <summary>Uses the APNs sandbox endpoints when true; otherwise production endpoints are used.</summary>
    public bool Sandbox { get; set; }
}

/// <summary>Dependency registration for ActivityKit push processing.</summary>
public static class ConcertLiveActivityHosting
{
    /// <summary>Registers ActivityKit persistence and, when enabled, its delivery worker.</summary>
    public static IServiceCollection AddConcertLiveActivities(this IServiceCollection services, ConcertLiveActivityOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        services.AddSingleton(options);
        if (!options.Enabled) return services;
        if (string.IsNullOrWhiteSpace(options.KeyPath) || string.IsNullOrWhiteSpace(options.KeyId) ||
            string.IsNullOrWhiteSpace(options.TeamId) || string.IsNullOrWhiteSpace(options.BundleId))
            throw new InvalidOperationException("Live Activity APNs key path, key ID, team ID and bundle ID are required.");

        services.AddSingleton<LiveActivityHttpClient>();
        services.AddSingleton<IApnsBroadcastClient>(sp => new ApnsBroadcastClient(
            sp.GetRequiredService<LiveActivityHttpClient>().Client,
            File.ReadAllText(options.KeyPath), options.KeyId!, options.TeamId!, options.BundleId!, options.Sandbox,
            sp.GetRequiredService<ILogger<ApnsBroadcastClient>>(),
            sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<ConcertLiveBroadcastProcessor>();
        services.AddHostedService<ConcertLiveBroadcastWorker>();
        services.AddSingleton<ILiveActivityApnsSender>(sp => new ConcertLiveActivityApnsSender(
            sp.GetRequiredService<LiveActivityHttpClient>().Client, new ApnsJwtOptions
            {
                CertFilePath = options.KeyPath, KeyId = options.KeyId, TeamId = options.TeamId, BundleId = options.BundleId
            }));
        
        return services;
    }

    private sealed class LiveActivityHttpClient : IDisposable
    {
        public HttpClient Client { get; } = new();
        public void Dispose() => Client.Dispose();
    }
}



