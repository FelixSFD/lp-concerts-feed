using Amazon.SimpleEmailV2;
using Microsoft.Extensions.DependencyInjection;

namespace Service.Email;

public static class EmailServiceRegistrationExtensions
{
    public static IServiceCollection AddEmailService(this IServiceCollection services)
    {
        services.AddAWSService<IAmazonSimpleEmailServiceV2>();
        services.AddScoped<EmailService>();
        return services;
    }
}