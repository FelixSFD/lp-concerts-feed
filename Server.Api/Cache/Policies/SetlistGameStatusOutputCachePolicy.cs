using Microsoft.AspNetCore.OutputCaching;

namespace Server.Api.Cache.Policies;

/// <summary>
/// Cache-Tag policy for dynamic cache of the status of the setlist guessing game.
/// It sets the expiration time in a way that if expires when the deadline for the guesses is reached
/// </summary>
internal sealed class SetlistGameStatusOutputCachePolicy(ILogger<SetlistGameStatusOutputCachePolicy> logger) : IOutputCachePolicy
{
    public const string HttpContextItemKey = "SetlistGameStatusNextDeadline";
    
    private static readonly TimeSpan MaximumExpirationTime = TimeSpan.FromHours(12);
    
    /// <inheritdoc />
    public ValueTask CacheRequestAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
    {
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask ServeFromCacheAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
        => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask ServeResponseAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
    {
        if (context.HttpContext.Items.TryGetValue(HttpContextItemKey, out var nextDeadlineObj) && nextDeadlineObj is DateTimeOffset nextDeadline)
        {
            var timeUntilNextDeadline = nextDeadline.Subtract(DateTimeOffset.UtcNow);
            if (timeUntilNextDeadline > MaximumExpirationTime)
            {
                context.ResponseExpirationTimeSpan = MaximumExpirationTime;
            }
            else if (timeUntilNextDeadline > TimeSpan.Zero)
            {
                context.ResponseExpirationTimeSpan = timeUntilNextDeadline;
            }
            else
            {
                context.ResponseExpirationTimeSpan = TimeSpan.FromHours(8);
            }
            
            Log.SetOutputCacheExpirationForSetlistGameStatus(logger, context.ResponseExpirationTimeSpan.Value);
        }
        else
        {
            Log.SetOutputCacheExpirationForSetlistGameStatusNotSet(logger);
        }
        
        return ValueTask.CompletedTask;
    }
}