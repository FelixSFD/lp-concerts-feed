namespace Server.Api;

internal static partial class Log
{
    [LoggerMessage(LogLevel.Debug, "Generating Apple Music developer token...")]
    public static partial void GeneratingAppleMusicDeveloperToken(ILogger logger);
    
    [LoggerMessage(LogLevel.Debug, "Generated Apple Music Developer Token: {token}")]
    public static partial void AppleMusicDeveloperTokenCreated(ILogger logger, string token);
    
    [LoggerMessage(10103, LogLevel.Debug, "User 'me' was requested. Resolved to user ID: {userId}")]
    public static partial void ResolvedParameterMeToUserId(ILogger logger, string userId);
    
    [LoggerMessage(10104, LogLevel.Warning, "User 'me' was requested, but the request was not authenticated!")]
    public static partial void ResolvedParameterMeToUserIdNotAuthenticated(ILogger logger);
    
    [LoggerMessage(10105, LogLevel.Trace, "Added output-cache tag for user: {userId}")]
    public static partial void AddedOutputCacheTagForUser(ILogger logger, string userId);
    
    [LoggerMessage(10106, LogLevel.Debug, "Evicted statistics cache for user: {userId}")]
    public static partial void EvictedStatisticsCacheForUser(ILogger logger, string userId);
    
    [LoggerMessage(10107, LogLevel.Warning, "Failed to evict statistics cache for user: {userId}")]
    public static partial void FailedToEvictStatisticsCacheForUser(ILogger logger, string userId, Exception exception);

    [LoggerMessage(10108, LogLevel.Warning, "Failed to trigger calendar generation job for subscription '{subscriptionId}'. It will be picked up by the hourly job.")]
    public static partial void FailedToTriggerCalendarGenerationJob(ILogger logger, string subscriptionId, Exception exception);
    
    [LoggerMessage(10109, LogLevel.Error, "User '{userId}' has no valid profile. The incoming credentials had a valid ID, but we couldn't find the account in the database.")]
    public static partial void UserHasNoValidProfile(ILogger logger, string userId, Exception? exception = null);
    
    [LoggerMessage(10110, LogLevel.Trace, "Added output-cache tag for setlist game result for concert: {concertId}")]
    public static partial void AddedOutputCacheTagForSetlistGameResult(ILogger logger, string concertId);

    [LoggerMessage(10111, LogLevel.Trace, "Added output-cache tag for setlist game result for tour: {tourId}")]
    public static partial void AddedOutputCacheTagForSetlistGameResultForTour(ILogger logger, string tourId);
    
    [LoggerMessage(10112, LogLevel.Debug, "Set output-cache expiration for setlist game status to {expirationTimeSpan}")]
    public static partial void SetOutputCacheExpirationForSetlistGameStatus(ILogger logger, TimeSpan expirationTimeSpan);

    [LoggerMessage(10113, LogLevel.Debug, "Output-cache expiration for setlist game status was not set")]
    public static partial void SetOutputCacheExpirationForSetlistGameStatusNotSet(ILogger logger);
}