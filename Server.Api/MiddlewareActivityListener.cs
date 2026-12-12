using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Common.Utils.Diagnostics;

namespace Server.Api;

/// <summary>Creates activities from ASP.NET Core middleware analysis events.</summary>
public sealed class MiddlewareActivityListener
    : IObserver<DiagnosticListener>,
      IObserver<KeyValuePair<string, object?>>,
      IDisposable
{
    private const string EventPrefix =
        "Microsoft.AspNetCore.MiddlewareAnalysis.";

    // Middleware instance IDs are shared across requests; activities are not.
    private readonly ConditionalWeakTable<HttpContext, ConcurrentDictionary<Guid, ConcurrentStack<Activity>>>
        _activities = new();

    private readonly List<IDisposable> _subscriptions = [];

    /// <inheritdoc />
    public void OnNext(DiagnosticListener listener)
    {
        if (listener.Name != "Microsoft.AspNetCore")
            return;

        _subscriptions.Add(
            listener.Subscribe(
                this,
                name => name.StartsWith(
                    EventPrefix,
                    StringComparison.Ordinal)));
    }

    /// <inheritdoc />
    public void OnNext(KeyValuePair<string, object?> value)
    {
        // DiagnosticListener's subscription predicate is only a producer-side optimization:
        // Write can still deliver unrelated events to every subscriber.
        if (value.Key is not (EventPrefix + "MiddlewareStarting") and
            not (EventPrefix + "MiddlewareFinished") and
            not (EventPrefix + "MiddlewareException"))
            return;

        var payload = value.Value;
        if (payload is null ||
            Get<HttpContext>(payload, "httpContext") is not { } context ||
            Get<object>(payload, "instanceId") is not Guid instanceId)
            return;

        switch (value.Key)
        {
            case EventPrefix + "MiddlewareStarting":
            {
                var name = Get<string>(payload, "name");
                if (name is null)
                    break;

                var activity = ActivitySourceProvider.Default.StartActivity(
                    $"Middleware: {name}",
                    ActivityKind.Internal);

                if (activity is null)
                    break;

                activity.SetTag("aspnetcore.middleware.name", name);
                activity.SetTag("http.request.method", context.Request.Method);
                activity.SetTag("url.path", context.Request.Path.Value);

                _activities.GetOrCreateValue(context)
                    .GetOrAdd(instanceId, _ => new ConcurrentStack<Activity>())
                    .Push(activity);
                break;
            }

            case EventPrefix + "MiddlewareFinished":
                StopActivity(context, instanceId);
                break;

            case EventPrefix + "MiddlewareException":
            {
                if (TryTakeActivity(context, instanceId, out var activity))
                {
                    var exception = Get<Exception>(payload, "exception");
                    activity.SetStatus(ActivityStatusCode.Error, exception?.Message);
                    if (exception is not null)
                        activity.SetTag("exception.type", exception.GetType().FullName);

                    activity.Stop();
                }

                break;
            }
        }
    }

    private void StopActivity(HttpContext context, Guid instanceId)
    {
        if (TryTakeActivity(context, instanceId, out var activity))
            activity.Stop();
    }

    private bool TryTakeActivity(HttpContext context, Guid instanceId, out Activity activity)
    {
        if (_activities.TryGetValue(context, out var activities) &&
            activities.TryGetValue(instanceId, out var stack) &&
            stack.TryPop(out var found))
        {
            activity = found;
            return true;
        }

        activity = null!;
        return false;
    }

    private static T? Get<T>(object payload, string property)
    {
        return payload.GetType()
            .GetProperty(property)?
            .GetValue(payload) is T result ? result : default;
    }

    /// <summary>Handles an observer error notification.</summary>
    public void OnError(Exception error) { }
    /// <summary>Handles an observer completion notification.</summary>
    public void OnCompleted() { }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
            subscription.Dispose();

        _subscriptions.Clear();
    }
}
