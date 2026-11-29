using dotAPNS.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Service.PushNotifications.Notifications;

namespace Service.PushNotifications;

public class PushNotificationSender(IApnsService apnsService) : IPushNotificationSender
{
    public Task SendNotificationAsync(BasePushNotification notification, string? userId = null,
        CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}


public static class PushNotificationSenderServiceRegistrationExtensions
{
    public static IServiceCollection AddPushNotificationSender(this IServiceCollection services)
    {
        services.AddApns();
        services.AddScoped<IPushNotificationSender, PushNotificationSender>();
        return services;
    }
}