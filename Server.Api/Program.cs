using System.Configuration;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Amazon;
using Amazon.CognitoIdentityProvider;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.DataModel;
using Amazon.S3;
using AppleDeveloperToken;
using Common.Contracts.Generated.Models;
using Common.Database;
using Common.Jobs;
using Common.Server.ClientIp;
using Common.Server.ExceptionHandling;
using Common.Telemetry;
using Common.Utils.Cache;
using Common.WikiMedia.Repositories;
using Database.Setlists;
using Database.Setlists.Repositories;
using Database.Tours;
using Database.Tours.Repositories;
using Database.Users;
using Database.Users.Repositories;
using LPCalendar.DataStructure.Converters;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Prometheus;
using Quartz;
using Quartz.Diagnostics;
using Server.Api;
using Server.Api.Cache;
using Server.Api.Cache.Policies;
using Server.Api.Config;
using Server.Api.ExceptionHandling;
using Server.Api.HealthChecks;
using Server.Api.RateLimiting;
using Service.PushNotifications;
using Service.Setlists;
using Service.Calendar;
using Service.Email;
using Service.SharePics;
using Service.TimeZones;
using Service.Tours;
using Service.Tours.Importer;
using Service.Tours.Syncing;
using Service.Users;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables("App_");

builder.Services.AddMiddlewareAnalysis();

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r =>
    {
        r.AddService("lpshows-api");
        r.AddAttributes([
            new KeyValuePair<string, object>("deployment.environment.name", builder.Configuration.GetValue<string>("OpenTelemetry:TelemetryEnvironmentName") ?? "default")
        ]);
    })
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation(o =>
            {
                o.Filter = httpContext =>
                {
                    // exclude OPTIONS
                    if (httpContext.Request.Method == "OPTIONS")
                        return false;
                    
                    // Exclude some static files (like Quartz dashboard assets) from tracing
                    if (httpContext.Request.Path.StartsWithSegments("/assets") ||
                        httpContext.Request.Path.StartsWithSegments("/_content") ||
                        httpContext.Request.Path.StartsWithSegments("/_blazor") ||
                        httpContext.Request.Path.StartsWithSegments("/_framework") ||
                        httpContext.Request.Path.StartsWithSegments("/swagger") ||
                        httpContext.Request.Path.StartsWithSegments("/swagger-ui"))
                        return false;

                    // Exclude health check and metrics endpoints from tracing
                    return !httpContext.Request.Path.StartsWithSegments("/health") 
                           && !httpContext.Request.Path.StartsWithSegments("/metrics");
                };
            })
            .AddEntityFrameworkCoreInstrumentation()
            .AddSource(ActivitySourceProvider.ActivitySourceName)
            .AddSource(QuartzInstrumentation.ActivitySourceName)
            .AddOtlpExporter();
    })
    .WithLogging(logging =>
    {
        var sendOtlpLogs = builder.Configuration.GetValue<bool>("OpenTelemetry:Alloy:SendLogs");
        if (sendOtlpLogs)
        {
            logging.AddOtlpExporter(options =>
            {
                options.Endpoint = new Uri(builder.Configuration.GetValue<string>("OpenTelemetry:Alloy:Url") ?? "http://alloy:4317");
                options.Protocol = OtlpExportProtocol.Grpc;
            });
        }
    });

builder.Services.AddHttpContextAccessor();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(
        policy =>
        {
            policy
                .WithOrigins(builder.Configuration.GetSection("CORS:AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"])
                .WithHeaders("*")
                .WithMethods(builder.Configuration.GetSection("CORS:AllowedMethods").Get<string[]>() ?? ["*"]);
        });
});

// Configure HTTP logging
builder.Services.AddHttpLogging(opt =>
{
    opt.LoggingFields = HttpLoggingFields.All;
    opt.ResponseBodyLogLimit = builder.Configuration.GetValue<int>("Logging:ResponseBodyLogLimit");
    opt.CombineLogs = true;
    
    // Allow some more headers to be logged
    opt.RequestHeaders.Add("Via");
    opt.RequestHeaders.Add("Referer");
    opt.RequestHeaders.Add("Cache-Control");
    opt.RequestHeaders.Add("X-Amz-Cf-Id");
    opt.RequestHeaders.Add("X-Forwarded-For");
    opt.RequestHeaders.Add("X-Forwarded-Server");
    opt.RequestHeaders.Add("X-Forwarded-Proto");
    opt.RequestHeaders.Add("X-Forwarded-Port");
    opt.RequestHeaders.Add("X-Forwarded-Host");
    opt.RequestHeaders.Add("X-Real-Ip");
    opt.RequestHeaders.Add("X-Warp-Provider");
    opt.RequestHeaders.Add("X-Warp-Trusted");
    
    opt.RequestHeaders.Add("X-LP-Request-Id");
    
    opt.ResponseHeaders.Add("Cache-Control");
    opt.ResponseHeaders.Add("Authorization");

    var additionalHeaders = builder.Configuration.GetSection("Logging:AdditionalHttpHeaders").Get<string[]>() ?? [];
    foreach (var header in additionalHeaders)
        opt.ResponseHeaders.Add(header);
});

// configure extension to read the client's IP from a request
builder.Services.UseClientIpFinder();

// Configure cache
builder.Services.AddResponseCaching(options =>
{
    options.SizeLimit = 128_000_000; // 128 MB
});
builder.Services.AddOutputCache(options =>
{
    options.SizeLimit = 128_000_000; // 128 MB
    
    // define policies
    options.AddPolicy(CachePolicyNames.Short, policy =>
    {
        policy.Cache()
            .Expire(TimeSpan.FromSeconds(CacheExpiration.Short));
    });
    options.AddPolicy(CachePolicyNames.Medium, policy =>
    {
        policy.Cache()
            .Expire(TimeSpan.FromSeconds(CacheExpiration.Medium));
    });
    options.AddPolicy(CachePolicyNames.Long, policy =>
    {
        policy.Cache()
            .Expire(TimeSpan.FromSeconds(CacheExpiration.Long));
    });
    options.AddPolicy(CachePolicyNames.VeryLong, policy =>
    {
        policy.Cache()
            .Expire(TimeSpan.FromSeconds(CacheExpiration.VeryLong));
    });
    options.AddPolicy(CachePolicyNames.BasicallyForever, policy =>
    {
        policy.Cache()
            .Expire(TimeSpan.FromSeconds(CacheExpiration.Maximum));
    });
    options.AddPolicy(CachePolicyNames.UserStatsDynamic, policy =>
    {
        policy.AddPolicy<UserStatsOutputCachePolicy>();
    });
    options.AddPolicy(CachePolicyNames.SetlistGameResultDynamic, policy =>
    {
        policy.AddPolicy<SetlistGameResultOutputCachePolicy>();
    });
    options.AddPolicy(CachePolicyNames.SetlistGameStatusDynamic, policy =>
    {
        policy.AddPolicy<SetlistGameStatusOutputCachePolicy>();
    });
});

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi("v3", opt =>
{
    opt.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Info.Version = "3.0.0";
        document.Info.Title = "LPshows.live API v3";
        document.Info.Description = "This is the API for the Linkin Park Concert Calendar fan project";
        
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes?[JwtBearerDefaults.AuthenticationScheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = JwtBearerDefaults.AuthenticationScheme,
            BearerFormat = "JWT",
            Description = "JWT Bearer authentication"
        };
        
        return Task.CompletedTask;
    });

    opt.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var requiresAuth = context.Description.ActionDescriptor?.EndpointMetadata
            .OfType<IAuthorizeData>()
            .Any() ?? false;

        if (!requiresAuth)
            return Task.CompletedTask;
        
        // Add Security Requirement
        var bearerSchemeRef = new OpenApiSecuritySchemeReference(JwtBearerDefaults.AuthenticationScheme, context.Document);
        operation.Security ??= new List<OpenApiSecurityRequirement>();
        operation.Security.Add(
            new OpenApiSecurityRequirement
            {
                [bearerSchemeRef] = []
            }
        );
        
        // Add additional documentation
        operation.Responses?.Add("401", new OpenApiResponse { Description = "Unauthorized: Credentials are missing or not valid" });
        operation.Responses?.Add("403", new OpenApiResponse { Description = "Forbidden: Credentials are valid, but the caller is not allowed to perform this operation" });
        
        return Task.CompletedTask;
    });
    
    opt.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        // Check if it's a MapIdentityApi action
        if (context.Description.ActionDescriptor is not ControllerActionDescriptor controllerActionDescriptor)
        {
            return Task.CompletedTask;
        }

        // For other controller actions, set OperationId based on controller and action names
        operation.OperationId = $"{controllerActionDescriptor.ActionName}";
        return Task.CompletedTask;
    });
});

var connectionString = builder.Configuration.GetConnectionString("lpdb") ??
                          throw new Exception("Connection string 'lpdb' missing!");

// read AWS Cognito configurations
var cognitoAppClientId = builder.Configuration["Cognito:AppClientId"] ?? throw new ConfigurationErrorsException("Cognito:AppClientId is missing!");
var cognitoUserPoolId = builder.Configuration["Cognito:UserPoolId"] ?? throw new ConfigurationErrorsException("Cognito:UserPoolId is missing!");
var cognitoAWSRegion = builder.Configuration["Cognito:AWSRegion"] ?? throw new ConfigurationErrorsException("Cognito:AWSRegion is missing!");

var validIssuer = $"https://cognito-idp.{cognitoAWSRegion}.amazonaws.com/{cognitoUserPoolId}";
var validAudience = cognitoAppClientId;

builder.Services.AddDbContextPool<SetlistsDbContext>(options =>
{
    options.UseMySQL(connectionString, dbContextBuilder =>
    {
        dbContextBuilder.EnableRetryOnFailure(10, TimeSpan.FromSeconds(30), null);
        dbContextBuilder.MigrationsAssembly(typeof(SetlistsDbContext).Assembly.FullName);
    });
    options.AddInterceptors(new EmptyStringToNullInterceptor());
});
builder.Services.AddDbContextPool<ToursDbContext>(options =>
{
    options.UseMySQL(connectionString, dbContextBuilder =>
    {
        dbContextBuilder.EnableRetryOnFailure(10, TimeSpan.FromSeconds(30), null);
        dbContextBuilder.MigrationsAssembly(typeof(ToursDbContext).Assembly.FullName);
    });
    options.AddInterceptors(new EmptyStringToNullInterceptor());
});
builder.Services.AddDbContextPool<UsersDbContext>(options =>
{
    options.UseMySQL(connectionString, dbContextBuilder =>
    {
        dbContextBuilder.EnableRetryOnFailure(10, TimeSpan.FromSeconds(30), null);
        dbContextBuilder.MigrationsAssembly(typeof(UsersDbContext).Assembly.FullName);
    });
    options.AddInterceptors(new EmptyStringToNullInterceptor());
});
builder.Services.AddScoped<ICountryRepository, SqlCountryRepository>();
builder.Services.AddScoped<IStateRepository, SqlStateRepository>();
builder.Services.AddScoped<ICityRepository, SqlCityRepository>();
builder.Services.AddScoped<IVenueRepository, SqlVenueRepository>();
builder.Services.AddScoped<ITourRepository, SqlTourRepository>();
builder.Services.AddScoped<IConcertTypeRepository, SqlConcertTypeRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IConcertRepository, SqlConcertRepository>();
builder.Services.AddScoped<IConcertNotificationHistoryRepository, SqlConcertNotificationHistoryRepository>();
builder.Services.AddScoped<IConcertLiveStatusRepository, SqlConcertLiveStatusRepository>();
builder.Services.AddScoped<IUserRepository, SqlUserRepository>();
builder.Services.AddScoped<ICalendarSubscriptionRepository, SqlCalendarSubscriptionRepository>();
builder.Services.AddScoped<IDeviceTokenRepository, SqlDeviceTokenRepository>();
builder.Services.AddScoped<ILiveActivityStartTokenRepository, SqlLiveActivityStartTokenRepository>();
builder.Services.AddScoped<IUserConcertBookmarkRepository, SqlUserConcertBookmarkRepository>();
builder.Services.AddScoped<IAlbumRepository, SqlAlbumRepository>();
builder.Services.AddScoped<LocationService>();
builder.Services.AddScoped<VenueService>();
builder.Services.AddScoped<TourService>();
builder.Services.AddScoped<ConcertService>();
builder.Services.AddScoped<ConcertLiveStatusService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddConcertSyncEngine();
builder.Services.AddLocationSyncEngines();
builder.Services.AddSetlistsService();
builder.Services.AddEmailService();
builder.Services.AddSingleton<IAmazonCognitoIdentityProvider>(_ =>
    new AmazonCognitoIdentityProviderClient(RegionEndpoint.GetBySystemName(cognitoAWSRegion)));
builder.Services.AddSingleton<IUserDirectory>(services =>
    new CognitoUserDirectory(services.GetRequiredService<IAmazonCognitoIdentityProvider>(), cognitoUserPoolId));
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<CalendarSubscriptionService>();
builder.Services.AddCalendarGeneration((services, opt) =>
{
    var frontendBaseUrl = services.GetRequiredService<IConfiguration>().GetValue<string>("Frontend:BaseUrl") ?? throw new ConfigurationErrorsException("Frontend:BaseUrl is missing!");
    opt.FrontendBaseUrl = frontendBaseUrl;
    return opt;
});
builder.Services.AddScoped<CalendarSubscriptionGenerationCoordinator>();
builder.Services.AddAWSService<IAmazonS3>();
builder.Services.AddAWSService<IAmazonDynamoDB>();
builder.Services.AddSingleton<IDynamoDBContext>(services =>
{
    var context = new DynamoDBContextBuilder()
        .WithDynamoDBClient(services.GetRequiredService<IAmazonDynamoDB>)
        .Build();
    context.RegisterCustomConverters();
    return context;
});
builder.Services.AddScoped<PushEndpointService>();
builder.Services.AddScoped<LiveActivityStartTokenService>();
builder.Services.AddSharePicService(
    builder.Configuration.GetValue<string>("SharePics:Gotenberg:BaseUrl") ?? throw new ConfigurationErrorsException("SharePics:GotenbergBaseUrl is missing!"),
    builder.Configuration.GetValue<string>("SharePics:TemplateBaseDir") ?? throw new ConfigurationErrorsException("SharePics:Templates:BaseDir is missing!")
);
builder.Services.AddTimeZoneService((serviceProvider, opt) =>
{
    var config = serviceProvider.GetRequiredService<IConfiguration>();
    opt.TimeZoneApiBaseUrl = config.GetValue<string>("TimeZoneDb:ApiBaseUrl") ?? throw new ConfigurationErrorsException("TimeZoneDb:ApiBaseUrl is missing!");
    opt.TimeZoneDbApiKey = config.GetValue<string>("TimeZoneDb:ApiKey") ?? throw new ConfigurationErrorsException("TimeZoneDb:ApiKey is missing!");
    return opt;
});
builder.Services.AddHttpClient();
builder.Services.AddScoped<IWikiMediaRepository, WikiMediaRepository>(b => new WikiMediaRepository(b.GetRequiredService<HttpClient>(),
    LinkinpediaImportService.LinkinpediaRestApiBaseUrl, LinkinpediaImportService.LinkinpediaActionApiBaseUrl, b.GetRequiredService<ILogger<WikiMediaRepository>>()));
builder.Services.AddScoped<TourdataWikitextParser>();
builder.Services.AddScoped<LinkinpediaImportConcertService>();
builder.Services.AddConcertImageUploadService();
builder.Services.AddSingleton<TokenGenerator>(b =>
{
    var config = b.GetRequiredService<IConfiguration>();
    var privateKey = config.GetAppleMusicPrivateKey() ?? throw new ConfigurationErrorsException("Apple Music private key not configured!");
    var teamId = config.GetAppleMusicTeamId() ?? throw new ConfigurationErrorsException("Apple Music team ID not configured!");
    var keyId = config.GetAppleMusicKeyId() ?? throw new ConfigurationErrorsException("Apple Music key ID not configured!");
    return new TokenGenerator(privateKey, teamId, keyId);
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("QuartzDashboard", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole("Admin");
    });
});

// Register share pic store
builder.Services.AddSharePicStoreS3(opt =>
{
    opt.BucketName = builder.Configuration.GetValue<string>("SharePics:BucketName") ??
                     throw new ConfigurationErrorsException("SharePics:BucketName is missing!");
});

// Configure rate limiting
builder.Services.AddRateLimitPolicies();

// Register Quartz
builder.Services.AddJobServices(builder.Configuration.GetValue<string>("Quartz:ConnectionString") ?? throw new ConfigurationErrorsException("Quartz:ConnectionString is missing!"), 
        builder.Configuration.GetValue<string>("Quartz:InstanceName", "LPshows"), 
    builder.Configuration.GetValue("Quartz:Dashboard:Readonly", true));

// Register authentication schemes, and specify the default authentication scheme
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.Authority = validIssuer;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateLifetime = true,
            // Note: Amazon Cognito returns the audience "aud" field in the ID Token, but not in the Access Token.
            // Instead, the audience is specified in the "client_id" field of the Access Token. So you'll have to manually validate the audience.
            // Second, if the AudienceValidator delegate is specified, it will be called regardless of whether ValidateAudience is set to false.
            AudienceValidator = (audiences, securityToken, validationParameters) =>
            {
                var castedToken = securityToken as JsonWebToken;
                var clientId = castedToken?.GetPayloadValue<string>("client_id");

                return validAudience == clientId;
            },
            ValidIssuer = validIssuer,
            ValidateIssuer = true,
            RoleClaimType = "cognito:groups"
        };
    });

// Register push notifications
builder.Services.AddPushNotificationSender(opt =>
{
    opt.ApnsCertificatePath = builder.Configuration.GetValue<string>("PushNotifications:ApnsCertificatePath") ?? throw new ConfigurationErrorsException("PushNotifications:ApnsCertificatePath is missing!");
    opt.ApnsCertificatePassword = builder.Configuration.GetValue<string>("PushNotifications:ApnsCertificatePassword");
});
builder.Services.AddBackgroundPushNotifications();
builder.Services.AddConcertLiveActivities(new ConcertLiveActivityOptions
{
    Enabled = builder.Configuration.GetValue<bool>("PushNotifications:LiveActivities:Enabled"),
    KeyPath = builder.Configuration["PushNotifications:LiveActivities:KeyPath"],
    KeyId = builder.Configuration["PushNotifications:LiveActivities:KeyId"],
    TeamId = builder.Configuration["PushNotifications:LiveActivities:TeamId"],
    BundleId = builder.Configuration["PushNotifications:LiveActivities:BundleId"],
    Sandbox = builder.Configuration.GetValue<bool>("PushNotifications:LiveActivities:Sandbox")
});

// register API controllers
builder.Services.AddControllers(options =>
    {
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<SetlistGuessItemTypeDto>(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter<RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum>(allowIntegerValues: false));
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

//Register Problem Details Service for API Errors
builder.Services.AddProblemDetails();
builder.Services.AddTransient<IProblemDetailsWriter, TextPlainProblemDetailsWriter>();

//Register the GlobalExceptionHandler
//Custom Global Exception Handler for HTTP Status Codes
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Configure health checks
builder.Services
    .AddHealthChecks()
    .AddCheck<DbConnectedHealthCheck>("Database Connection");

var app = builder.Build();

// Register the MiddlewareActivityListener to listen for middleware events and create activities
using var middlewareListener = new MiddlewareActivityListener();
using var subscription =
    DiagnosticListener.AllListeners.Subscribe(middlewareListener);

//Add exception handler in the middleware
app.UseExceptionHandler();

// Add Middleware so that the http status codes that do not return a JSON body will return a JSON body
app.UseStatusCodePages();

// run DB migrations
using (var scope = app.Services.CreateScope())
{
    var toursDb = scope.ServiceProvider.GetRequiredService<ToursDbContext>();
    await toursDb.Database.MigrateAsync();
    
    // Make sure some ConcertTypes exist
    await toursDb.SeedConcertTypes();
    
    var setlistsDb = scope.ServiceProvider.GetRequiredService<SetlistsDbContext>();
    await setlistsDb.Database.MigrateAsync();
    
    var usersDb = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
    await usersDb.Database.MigrateAsync();
}

// Register jobs
await app.RegisterScheduledJobs();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("EnableSwaggerUI"))
{
    app.MapGet("/openapi/v3.yaml", () => Results.File(
        Path.Combine(
            AppContext.BaseDirectory,
            "openapi_v3.yaml"),
        "text/yaml"));
    
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v3.yaml", "LPshows API");
    });
}

// enable HTTP logging & metrics for all requests except health checks
app.UseWhen(context => !context.Request.Path.StartsWithSegments("/health") 
                       && !context.Request.Path.StartsWithSegments("/metrics"), appBuilder =>
{
    appBuilder.UseHttpLogging();
    appBuilder.UseHttpMetrics();
});

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();

app.UseOutputCache();

app.UseRateLimiter();

if (app.Configuration.GetValue("Quartz:Dashboard:Enabled", false))
{
    app.MapQuartzDashboard().AllowAnonymous().DisableAntiforgery();
}

app.MapControllers();
app.MapHealthChecks("/health");
app.MapMetrics();

app.MapStaticAssets();

app.Run();