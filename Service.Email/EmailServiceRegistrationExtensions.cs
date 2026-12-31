using Amazon.SimpleEmailV2;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Service.Email;

public static class EmailServiceRegistrationExtensions
{
    public static IServiceCollection AddEmailService(this IServiceCollection services)
    {
        services.AddAWSService<IAmazonSimpleEmailServiceV2>();
        services.AddScoped<EmailService>();
        services.AddScoped<EmailTemplateRenderer>(serviceProvider =>
        {
            var config = serviceProvider.GetRequiredService<IConfiguration>();
            var templateBaseDir = config["Email:TemplateBaseDir"] ?? throw new InvalidOperationException("Email:TemplateBaseDir configuration is missing");
            var frontendBaseUrl = config["Frontend:BaseUrl"] ?? throw new InvalidOperationException("Frontend:BaseUrl configuration is missing");
            return new EmailTemplateRenderer(templateBaseDir, frontendBaseUrl);
        });
        return services;
    }
}