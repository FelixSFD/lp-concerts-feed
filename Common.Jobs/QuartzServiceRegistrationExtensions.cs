using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using Quartz;

namespace Common.Jobs;

public static class QuartzServiceRegistrationExtensions
{
    /// <summary>
    /// Configures the Quartz services with MySQL storage and adds the Quartz server to the service collection.
    /// </summary>
    /// <param name="services"></param>
    /// <param name="connectionString">Connection string to the DB that stores the job data</param>
    /// <param name="instanceName">Name of the instance</param>
    /// <param name="dashboardReadonly">true, if the dashboard is readonly</param>
    /// <returns></returns>
    public static IServiceCollection AddJobServices(this IServiceCollection services, string connectionString, string instanceName, bool dashboardReadonly = true)
    {
        services.AddQuartz(q =>
        {
            q.ConfigureScheduler(options =>
            {
                options.InstanceId = $"{Environment.MachineName}_{instanceName}";
                options.InstanceName = instanceName;
                options.DefaultTimeZone = TimeZoneInfo.Utc;
            });
            
            q.UsePersistentStore(store =>
            {
                store.UseMySqlConnector(connectionString);
                store.UseWeaselForMySql();
                store.UseClustering();
            });

            // add the jobs from attributes
            q.AddDeclaredJobs();
        });
        
        services.AddQuartzExecutionHistory(options =>
        {
            options.RecordInput = true;
        });
        
        services.AddQuartzHostedService(options =>
        {
            options.WaitForJobsToComplete = true;
        });
        
        services.AddQuartzDashboard(options =>
        {
            options.DashboardPath = "/quartz";
            options.ReadOnly = dashboardReadonly;
        });
        
        return services;
    }

    public static async Task<IApplicationBuilder> RegisterScheduledJobs(this IApplicationBuilder app)
    {
        return app;
    }
}