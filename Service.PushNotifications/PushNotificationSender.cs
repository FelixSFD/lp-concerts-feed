using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using Common.Telemetry;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using dotAPNS;
using dotAPNS.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Prometheus;
using Service.PushNotifications.Exceptions;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

internal class PushNotificationSender(IApnsService apnsService, X509Certificate2 apnsCertificate,
    IDeviceTokenRepository devices, IEnumerable<IPushNotificationRecipientFilter> filters,
    ILogger<PushNotificationSender> logger, TimeProvider timeProvider) : IPushNotificationSender
{
    private static readonly ActivitySource ActivitySource = ActivitySourceProvider.Default;
    
    private const string NotificationMetricLabelUserIdAll = "all";
    
    private static readonly Counter NotificationsSentToDevicesCounter = Metrics.CreateCounter(
        "lpshows_push_notifications_sent_to_devices_total", 
        "Counts the number of push notifications sent to devices, labeled by notification type, platform and user ID",
        new CounterConfiguration
        {
            LabelNames = ["notificationType", "platform", "userId"]
        });
    
    private static readonly Counter NotificationsSentToDevicesErrorCounter = Metrics.CreateCounter(
        "lpshows_push_notifications_sent_to_devices_error_total", 
        "Counts the number of push notifications sent to devices that resulted in an error, labeled by notification type, platform and user ID",
        new CounterConfiguration
        {
            LabelNames = ["notificationType", "platform", "userId"]
        });
    
    private static readonly Counter NotificationsTriggeredCounter = Metrics.CreateCounter(
        "lpshows_push_notifications_triggered_total", 
        "Counts the number of push notifications triggered, labeled by notification type and user ID. This number can be lower than the total notifications sent because it does not reflect the number of devices",
        new CounterConfiguration
        {
            LabelNames = ["notificationType", "userId"]
        });
    
    public async Task SendNotificationAsync(BasePushNotification notification, string? userId = null,
        CancellationToken cancellationToken = default)
    {
        await SendNotificationCoreAsync(notification, userId, false, cancellationToken);
    }

    /// <inheritdoc />
    public Task<bool> SendNotificationToAllAsync(BasePushNotification notification,
        CancellationToken cancellationToken = default) =>
        SendNotificationCoreAsync(notification, null, true, cancellationToken);

    private async Task<bool> SendNotificationCoreAsync(BasePushNotification notification, string? userId,
        bool reportFailures, CancellationToken cancellationToken)
    {
        using var activity = ActivitySource.StartActivity();
        activity?.AddTag("notificationType", notification.TypeName);
        activity?.AddTag("userId", userId ?? "all");
        
        cancellationToken.ThrowIfCancellationRequested();
        
        // Load the filter for the notification type. We need exactly one filter per notification type, otherwise we throw an exception.
        var filter = filters.SingleOrDefault(f => f.NotificationType == notification.GetType())
            ?? throw new InvalidOperationException($"No recipient filter registered for {notification.GetType().FullName}.");
        
        NotificationsTriggeredCounter
            .WithLabels(notification.TypeName, userId ?? NotificationMetricLabelUserIdAll)
            .Inc();
        
        var needsSaveTokenDo = false;
        var allSendsSucceeded = true;
        await foreach (var device in devices.FindRecipientsAsync(DeviceTokenDo.PlatformApple, userId, cancellationToken))
        {
            // send the actual notification
            var (succeeded, needsSave) = await SendNotificationToDeviceAsync(notification, device, filter, cancellationToken);
            allSendsSucceeded &= succeeded;
            needsSaveTokenDo |= needsSave;
        }
        
        // the device token DO might have been updated (last used, expired, etc.), so we need to save the changes to the database
        if (needsSaveTokenDo)
        {
            try
            {
                await devices.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                Log.FailedToSaveUpdatedTokenMetadata(logger, ex);
                if (reportFailures) allSendsSucceeded = false;
            }
        }

        return allSendsSucceeded;
    }

    /// <summary>
    /// Sends a push notification to a specific device token, applying the recipient filter to determine if the notification should be sent.
    /// If the device token is expired, it will be marked as such in the database.
    /// </summary>
    /// <param name="notification">The push notification to send.</param>
    /// <param name="device">The device token to send the notification to.</param>
    /// <param name="filter">The recipient filter to determine if the notification should be sent.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Whether the send succeeded and whether the device token needs to be saved.</returns>
    private async Task<(bool Succeeded, bool NeedsSave)> SendNotificationToDeviceAsync(BasePushNotification notification,
        DeviceTokenDo device, IPushNotificationRecipientFilter filter, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        using var activity = ActivitySource.StartActivity();
        activity?.AddTag("deviceTokenId", device.Id);
        activity?.AddTag("deviceTokenPlatform", device.Platform);
        activity?.AddTag("deviceTokenUserId", device.UserId ?? "anonymous");
        
        // Anonymous devices receive everything and filter notifications locally.
        if (device.UserId is not null && !await filter.CanReceiveAsync(notification, device, cancellationToken))
            return (true, false);

        cancellationToken.ThrowIfCancellationRequested();
        
        var needsSaveTokenDo = false;
        var apnsPayload = notification.GetApnsMessagePayload().AddToken(device.Token);
        Log.GeneratedApnsPayload(logger, apnsPayload.Category);

        try
        {
            await SendApnsNotificationAsync(apnsPayload, cancellationToken);
            Log.NotificationSentToDevice(logger, notification.TypeName, device.Id);
            device.LastUsedAt = timeProvider.GetUtcNow();
            devices.Update(device);
            needsSaveTokenDo = true;
        }
        catch (DeviceTokenExpiredException)
        {
            Log.DeviceTokenExpired(logger, device.Id);
            MarkDeviceTokenAsExpired(device);
            needsSaveTokenDo = true;
        }
        catch (Exception ex)
        {
            Log.FailedToSendNotificationToDevice(logger, notification.TypeName, device.Id, ex);
            NotificationsSentToDevicesErrorCounter
                .WithLabels(notification.TypeName, device.Platform, device.UserId ?? NotificationMetricLabelUserIdAll)
                .Inc();
            return (false, false);
        }
        
        NotificationsSentToDevicesCounter
            .WithLabels(notification.TypeName, device.Platform, device.UserId ?? NotificationMetricLabelUserIdAll)
            .Inc();

        return (true, needsSaveTokenDo);
    }


    private async Task SendApnsNotificationAsync(ApplePush apnsPayload, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        using var activity = ActivitySource.StartActivity();
        activity?.AddTag("apnsCategory", apnsPayload.Category);
        
        var response = await apnsService.SendPush(apnsPayload, apnsCertificate, true);
        if (response.IsSuccessful)
        {
            Log.PushNotificationSent(logger, apnsPayload.Category);
        }
        else
        {
            Log.FailedToSendPushNotification(logger, apnsPayload.Category, response.Reason);

            throw response.Reason switch
            {
                ApnsResponseReason.ExpiredToken => new DeviceTokenExpiredException(apnsPayload.Token),
                _ => new PushNotificationSenderException(
                    $"Failed to send push notification. APNS response: {response.Reason} - {response.ReasonString}")
            };
        }
    }
    
    /// <summary>
    /// Marks a device token as expired in the database. This is usually done when the server receives a response from APNS indicating that the token is no longer valid.
    /// </summary>
    /// <remarks>This method will not save the changes. Make sure to call <see cref="IDeviceTokenRepository.SaveChangesAsync(CancellationToken)"/> afterwards.</remarks>
    /// <param name="deviceToken"></param>
    private void MarkDeviceTokenAsExpired(DeviceTokenDo deviceToken)
    {
        using var activity = ActivitySource.StartActivity();
        activity?.AddTag("deviceTokenId", deviceToken.Id);
        
        try
        {
            deviceToken.ExpiresAt = timeProvider.GetUtcNow();
            devices.Update(deviceToken);
        } catch (Exception ex)
        {
            Log.FailedToMarkDeviceTokenAsExpired(logger, deviceToken.Id, ex);
        }
    }
}

public class PushNotificationSenderOptions
{
    public string ApnsCertificatePath { get; set; } = string.Empty;
    public string? ApnsCertificatePassword { get; set; } = null;
}


public static class PushNotificationSenderServiceRegistrationExtensions
{
    /// <summary>
    /// Adds the <see cref="PushNotificationSender"/> to the services with a specified configuration
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configure"></param>
    /// <returns></returns>
    public static IServiceCollection AddPushNotificationSender(this IServiceCollection services, Action<PushNotificationSenderOptions>? configure = null)
    {
        var options = new PushNotificationSenderOptions();
        configure?.Invoke(options);
        services.AddApns();
        
        // Register all recipient filters automatically by scanning the assembly for implementations of IPushNotificationRecipientFilter
        Assembly.GetAssembly(typeof(PushNotificationSender))?.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IPushNotificationRecipientFilter).IsAssignableFrom(t))
            .ToList()
            .ForEach(t => services.AddScoped(typeof(IPushNotificationRecipientFilter), t));
        
        services.AddScoped<IPushNotificationSender, PushNotificationSender>(provider =>
        {
            var logger = provider.GetRequiredService<ILogger<PushNotificationSender>>();
            var apnsService = provider.GetRequiredService<IApnsService>();
            var apnsCertificate = new X509Certificate2(options.ApnsCertificatePath, options.ApnsCertificatePassword);
            return new PushNotificationSender(apnsService, apnsCertificate,
                provider.GetRequiredService<IDeviceTokenRepository>(),
                provider.GetServices<IPushNotificationRecipientFilter>(), logger,
                provider.GetService<TimeProvider>() ?? TimeProvider.System);
        });
        return services;
    }
}