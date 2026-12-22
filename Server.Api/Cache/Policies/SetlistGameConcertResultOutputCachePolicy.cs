using Common.Utils;
using Microsoft.AspNetCore.OutputCaching;

namespace Server.Api.Cache.Policies;

/// <summary>
/// Cache-Tag policy for dynamic cache of the results of the setlist guessing game for a concert
/// </summary>
internal sealed class SetlistGameConcertResultOutputCachePolicy(ILogger<SetlistGameConcertResultOutputCachePolicy> logger) : IOutputCachePolicy
{
    /// <inheritdoc />
    public ValueTask CacheRequestAsync(
        OutputCacheContext context,
        CancellationToken cancellationToken)
    {
        var concertId = context.HttpContext.Request.RouteValues["concertId"]?.ToString();

        if (string.IsNullOrEmpty(concertId))
            return ValueTask.CompletedTask;
        
        context.Tags.Add(CacheTags.SetlistGameResultForConcert(concertId));
        Log.AddedOutputCacheTagForSetlistGameResult(logger, concertId);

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
        var response = context.HttpContext.Response;

        // By default, only 200 would be cached, but in this case, we also want to cache 201 responses (created resources)
        context.AllowCacheStorage = response.StatusCode is StatusCodes.Status201Created or StatusCodes.Status200OK;
        
        return ValueTask.CompletedTask;
    }
}