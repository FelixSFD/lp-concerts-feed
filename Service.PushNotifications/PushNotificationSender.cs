using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using Common.Utils.Diagnostics;
using dotAPNS;
using dotAPNS.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

internal class PushNotificationSender(IApnsService apnsService, PushNotificationSenderOptions options, X509Certificate2 apnsCertificate, ILogger<PushNotificationSender> logger) : IPushNotificationSender
{
    private static readonly ActivitySource ActivitySource = ActivitySourceProvider.Default;
    
    public async Task SendNotificationAsync(BasePushNotification notification, string? userId = null,
        CancellationToken cancellationToken = default)
    {
        using var activity = ActivitySource.StartActivity();
        
        var apnsPayload = notification.GetApnsMessagePayload();
        Log.GeneratedApnsPayload(logger, apnsPayload.Category);
        
        await SendApnsNotificationAsync(apnsPayload, cancellationToken);
    }
    
    
    private async Task SendApnsNotificationAsync(ApplePush apnsPayload, CancellationToken cancellationToken)
    {
        var response = await apnsService.SendPush(apnsPayload, apnsCertificate, true);
        if (response.IsSuccessful)
        {
            Log.PushNotificationSent(logger, apnsPayload.Category);
        }
        else
        {
            Log.FailedToSendPushNotification(logger, apnsPayload.Category, response.Reason);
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
        services.AddScoped<IPushNotificationSender, PushNotificationSender>(provider =>
        {
            var logger = provider.GetRequiredService<ILogger<PushNotificationSender>>();
            var apnsService = provider.GetRequiredService<IApnsService>();
            var apnsCertificate = X509Certificate2.CreateFromEncryptedPemFile(options.ApnsCertificatePath, options.ApnsCertificatePassword ?? string.Empty);
            return new PushNotificationSender(apnsService, options, apnsCertificate, logger);
        });
        return services;
    }
}