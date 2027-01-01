using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Service.PushNotifications.Notifications;
using Xunit;

namespace Service.PushNotifications.Tests;

public class BackgroundPushNotificationTests
{
    [Fact]
    public async Task Queue_RejectsWhenFullAndPreservesAcceptedNotifications()
    {
        var queue = new PushNotificationQueue(NullLogger<PushNotificationQueue>.Instance, 1);
        var first = Notification("first");

        Assert.True(queue.TryEnqueue(first, "user"));
        Assert.False(queue.TryEnqueue(Notification("dropped")));

        await using var reader = queue.ReadAllAsync(CancellationToken.None).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        Assert.Same(first, reader.Current.Notification);
        Assert.Equal("user", reader.Current.UserId);
        Assert.True(queue.TryEnqueue(Notification("next")));
    }

    [Fact]
    public async Task Worker_UsesNewScopeForEachMessageAndContinuesAfterFailure()
    {
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var created = 0;
        var disposed = 0;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBackgroundPushNotifications();
        services.AddScoped<IPushNotificationSender>(_ =>
            new TestSender(Interlocked.Increment(ref created), firstStarted, releaseFirst, secondSent,
                () => Interlocked.Increment(ref disposed)));
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var queue = provider.GetRequiredService<IPushNotificationQueue>();
        var worker = provider.GetServices<IHostedService>().OfType<BackgroundPushNotificationService>().Single();
        await worker.StartAsync(CancellationToken.None);
        try
        {
            Assert.True(queue.TryEnqueue(Notification("first")));
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(queue.TryEnqueue(Notification("second"), "user"));
            Assert.False(secondSent.Task.IsCompleted);
            releaseFirst.SetResult();
            await secondSent.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            releaseFirst.TrySetResult();
            await worker.StopAsync(CancellationToken.None);
        }

        Assert.Equal(2, created);
        Assert.Equal(2, disposed);
    }

    [Fact]
    public void Registration_UsesOneSharedQueue()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBackgroundPushNotifications();
        using var provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<PushNotificationQueue>(), provider.GetRequiredService<IPushNotificationQueue>());
        Assert.Single(provider.GetServices<IHostedService>().OfType<BackgroundPushNotificationService>());
    }

    private static StageTimeConfirmedNotification Notification(string id) => new()
    {
        ConcertId = id,
        MainStageTime = new DateTime(2026, 6, 30, 18, 0, 0, DateTimeKind.Utc),
        CityName = "Munich",
        CountryName = "Germany",
        TimeZone = TimeZoneInfo.Utc
    };

    private sealed class TestSender(int instance, TaskCompletionSource firstStarted, TaskCompletionSource releaseFirst,
        TaskCompletionSource secondSent, Action onDispose) : IPushNotificationSender, IDisposable
    {
        public async Task SendNotificationAsync(BasePushNotification notification, string? userId = null,
            CancellationToken cancellationToken = default)
        {
            if (instance == 1)
            {
                firstStarted.TrySetResult();
                await releaseFirst.Task.WaitAsync(cancellationToken);
                throw new InvalidOperationException("Simulated send failure");
            }

            Assert.Equal("second", Assert.IsType<StageTimeConfirmedNotification>(notification).ConcertId);
            Assert.Equal("user", userId);
            secondSent.TrySetResult();
        }

        public Task<bool> SendNotificationToAllAsync(BasePushNotification notification,
            CancellationToken cancellationToken = default) => Task.FromResult(true);

        public void Dispose() => onDispose();
    }
}
