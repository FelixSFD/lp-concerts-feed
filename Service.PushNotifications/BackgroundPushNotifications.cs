using System.Diagnostics;
using System.Threading.Channels;
using Common.Utils.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

internal sealed record QueuedPushNotification(BasePushNotification Notification, string? UserId);

/// <summary>
/// A best-effort in-memory queue for push notifications.
/// Notifications are processed in the order they are enqueued, and if the queue is full, new notifications will be dropped.
/// </summary>
internal sealed class PushNotificationQueue(ILogger<PushNotificationQueue> logger, int capacity = 1000)
    : IPushNotificationQueue
{
    private readonly Channel<QueuedPushNotification> _channel = Channel.CreateBounded<QueuedPushNotification>(new BoundedChannelOptions(capacity)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait
    });

    public bool TryEnqueue(BasePushNotification notification, string? userId = null)
    {
        ArgumentNullException.ThrowIfNull(notification);
        if (_channel.Writer.TryWrite(new QueuedPushNotification(notification, userId)))
            return true;

        Log.PushNotificationQueueFull(logger, notification.TypeName);
        return false;
    }

    internal IAsyncEnumerable<QueuedPushNotification> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>
/// Background service that processes queued push notifications and sends them using the registered push notification sender.
/// </summary>
/// <param name="queue"></param>
/// <param name="scopeFactory"></param>
/// <param name="logger"></param>
internal sealed class BackgroundPushNotificationService(
    PushNotificationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<BackgroundPushNotificationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var item in queue.ReadAllAsync(stoppingToken))
            {
                Log.ProcessingQueuedNotificationOfTypeStart(logger, item.Notification.TypeName);
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var sender = scope.ServiceProvider.GetRequiredService<IPushNotificationSender>();
                    await sender.SendNotificationAsync(item.Notification, item.UserId, stoppingToken);
                    Log.ProcessingQueuedNotificationOfTypeSuccess(logger, item.Notification.TypeName);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Log.BackgroundPushNotificationFailed(logger, item.Notification.TypeName, ex);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Pending notifications are intentionally discarded when the host stops.
            Log.StoppingNotificationQueueProcessing(logger);
        }
    }
}

/// <summary>
/// Registers the best-effort in-memory background push notification queue.
/// </summary>
public static class BackgroundPushNotificationServiceRegistrationExtensions
{
    /// <summary>
    /// Adds the queue and its hosted worker. The push notification sender must also be registered.
    /// </summary>
    public static IServiceCollection AddBackgroundPushNotifications(this IServiceCollection services)
    {
        services.AddSingleton<PushNotificationQueue>();
        services.AddSingleton<IPushNotificationQueue>(provider => provider.GetRequiredService<PushNotificationQueue>());
        services.AddHostedService<BackgroundPushNotificationService>();
        return services;
    }
}
