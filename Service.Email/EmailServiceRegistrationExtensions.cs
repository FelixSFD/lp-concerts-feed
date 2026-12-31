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
            return new EmailTemplateRenderer(config["Email:TemplateBaseDir"] ?? throw new InvalidOperationException("Email:TemplateBaseDir configuration is missing"));
        });
        return services;
    }
}