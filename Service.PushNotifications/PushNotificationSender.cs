using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using Common.Utils.Diagnostics;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using dotAPNS;
using dotAPNS.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Service.PushNotifications.Exceptions;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

internal class PushNotificationSender(IApnsService apnsService, X509Certificate2 apnsCertificate,
    IDeviceTokenRepository devices, IEnumerable<IPushNotificationRecipientFilter> filters,
    ILogger<PushNotificationSender> logger) : IPushNotificationSender
{
    private static readonly ActivitySource ActivitySource = ActivitySourceProvider.Default;
    
    public async Task SendNotificationAsync(BasePushNotification notification, string? userId = null,
        CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySource.StartActivity();
        activity?.AddTag("notificationType", notification.TypeName);
        activity?.AddTag("userId", userId ?? "all");
        
        cancellationToken.ThrowIfCancellationRequested();
        var filter = filters.SingleOrDefault(f => f.NotificationType == notification.GetType())
            ?? throw new InvalidOperationException($"No recipient filter registered for {notification.GetType().FullName}.");

        var needsSaveTokenDo = false;
        await foreach (var device in devices.FindRecipientsAsync(DeviceTokenDo.PlatformApple, userId, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Anonymous devices receive everything and filter notifications locally.
            if (device.UserId is not null && !await filter.CanReceiveAsync(notification, device, cancellationToken))
                continue;

            cancellationToken.ThrowIfCancellationRequested();
            
            var apnsPayload = notification.GetApnsMessagePayload().AddToken(device.Token);
            Log.GeneratedApnsPayload(logger, apnsPayload.Category);

            try
            {
                await SendApnsNotificationAsync(apnsPayload, cancellationToken);
                Log.NotificationSentToDevice(logger, notification.TypeName, device.Id);
                device.LastUsedAt = DateTimeOffset.UtcNow;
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
            }
        }
        
        if (needsSaveTokenDo)
        {
            try
            {
                await devices.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                Log.FailedToSaveUpdatedTokenMetadata(logger, ex);
            }
        }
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
            deviceToken.ExpiresAt = DateTimeOffset.UtcNow;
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
                provider.GetServices<IPushNotificationRecipientFilter>(), logger);
        });
        return services;
    }
}