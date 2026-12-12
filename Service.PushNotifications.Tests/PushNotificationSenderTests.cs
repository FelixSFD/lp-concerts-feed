using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using dotAPNS;
using dotAPNS.AspNetCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Service.PushNotifications.Notifications;
using Service.PushNotifications.Notifications.RecipientFilters;
using Xunit;

namespace Service.PushNotifications.Tests;

public class PushNotificationSenderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 14, 30, 45, TimeSpan.Zero);
    private static readonly TimeProvider Clock = new FixedTimeProvider(Now);
    private readonly ILogger<StageTimeConfirmedRecipientFilter> _filterLogger =
        NullLogger<StageTimeConfirmedRecipientFilter>.Instance;
    
    [Theory]
    [InlineData(null, NotificationBookmarkStatuses.None, true)]
    [InlineData(null, NotificationBookmarkStatuses.Bookmarked, false)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.None, NotificationBookmarkStatuses.None, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Bookmarked, NotificationBookmarkStatuses.Bookmarked, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, NotificationBookmarkStatuses.Attending, true)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, NotificationBookmarkStatuses.Bookmarked, false)]
    [InlineData(UserConcertBookmarkDo.BookmarkStatus.Attending, NotificationBookmarkStatuses.Bookmarked | NotificationBookmarkStatuses.Attending, true)]
    [InlineData((UserConcertBookmarkDo.BookmarkStatus)99, NotificationBookmarkStatuses.All, false)]
    public async Task StageTimeFilter_UsesBookmarkStatus(UserConcertBookmarkDo.BookmarkStatus? status,
        NotificationBookmarkStatuses selected, bool expected)
    {
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        using var cts = new CancellationTokenSource();
        bookmarks.GetByUserIdAndConcertIdAsync("user", "concert", cts.Token).Returns(status is null ? null :
            new UserConcertBookmarkDo { UserId = "user", ConcertId = "concert", Status = status.Value });
        IPushNotificationRecipientFilter filter = new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger);
        var device = Device("token", "user", selected);

        Assert.Equal(expected, await filter.CanReceiveAsync(Notification(), device, cts.Token));
        await bookmarks.Received(1).GetByUserIdAndConcertIdAsync("user", "concert", cts.Token);
    }

    [Theory]
    [InlineData(false, NotificationBookmarkStatuses.All)]
    [InlineData(true, NotificationBookmarkStatuses.Empty)]
    public async Task StageTimeFilter_DisabledOrEmpty_DoesNotLoadBookmark(bool enabled, NotificationBookmarkStatuses selected)
    {
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        IPushNotificationRecipientFilter filter = new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger);
        var device = Device("token", "user", selected);
        device.ReceiveMainStageTimeUpdates = enabled;

        Assert.False(await filter.CanReceiveAsync(Notification(), device, CancellationToken.None));
        await bookmarks.DidNotReceive().GetByUserIdAndConcertIdAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Broadcast_SendsDistinctPayloadsToEligibleAndAnonymousDevices()
    {
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        bookmarks.GetByUserIdAndConcertIdAsync("attending", "concert", Arg.Any<CancellationToken>())
            .Returns(new UserConcertBookmarkDo { UserId = "attending", ConcertId = "concert", Status = UserConcertBookmarkDo.BookmarkStatus.Attending });
        var anonymous = Device("anonymous", null, NotificationBookmarkStatuses.Empty);
        anonymous.ReceiveMainStageTimeUpdates = false;
        var disabled = Device("disabled", "attending", NotificationBookmarkStatuses.All);
        disabled.ReceiveMainStageTimeUpdates = false;
        var registrations = new[]
        {
            anonymous, Device("one", "attending", NotificationBookmarkStatuses.Attending),
            Device("two", "attending", NotificationBookmarkStatuses.All),
            Device("excluded", "attending", NotificationBookmarkStatuses.Bookmarked), disabled,
            Device("no-bookmark", "other", NotificationBookmarkStatuses.None),
            new DeviceTokenDo { Token = "android", Platform = "Android", UserId = "attending" }
        };
        var devices = Repository(registrations);
        var apns = Substitute.For<IApnsService>();
        var sent = new List<ApplePush>();
        using var certificate = CreateCertificate();
        apns.SendPush(Arg.Do<ApplePush>(sent.Add), certificate, true).Returns(ApnsResponse.Successful());
        var sender = Sender(apns, certificate, devices, new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger));

        await sender.SendNotificationAsync(Notification());

        Assert.Equal(["anonymous", "one", "two", "no-bookmark"], sent.Select(p => p.Token));
        Assert.Equal(sent.Count, sent.Distinct().Count());
        Assert.All(sent, p => Assert.Equal("concertStartTimeConfirmed", p.Category));
        devices.Received(1).FindRecipientsAsync(DeviceTokenDo.PlatformApple, null, CancellationToken.None);
        await bookmarks.DidNotReceive().GetByUserIdAndConcertIdAsync(Arg.Is<string>(id => id == null), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TargetedSend_OnlySendsToSelectedUsersDevices()
    {
        var devices = Repository([Device("one", "user"), Device("two", "user"), Device("other", "other"), Device("anonymous", null)]);
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        var apns = Substitute.For<IApnsService>();
        var sent = new List<ApplePush>();
        using var certificate = CreateCertificate();
        apns.SendPush(Arg.Do<ApplePush>(sent.Add), certificate, true).Returns(ApnsResponse.Successful());
        var sender = Sender(apns, certificate, devices, new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger));
        using var cts = new CancellationTokenSource();

        await sender.SendNotificationAsync(Notification(), "user", cts.Token);

        Assert.Equal(["one", "two"], sent.Select(p => p.Token));
        devices.Received(1).FindRecipientsAsync(DeviceTokenDo.PlatformApple, "user", cts.Token);
    }

    [Fact]
    public async Task MissingFilter_FailsBeforeLoadingRecipients()
    {
        var devices = Substitute.For<IDeviceTokenRepository>();
        using var certificate = CreateCertificate();
        var sender = Sender(Substitute.For<IApnsService>(), certificate, devices);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendNotificationAsync(Notification()));
        devices.DidNotReceive().FindRecipientsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DuplicateFilters_FailBeforeLoadingRecipients()
    {
        var devices = Substitute.For<IDeviceTokenRepository>();
        var bookmarks = Substitute.For<IUserConcertBookmarkRepository>();
        using var certificate = CreateCertificate();
        var sender = Sender(Substitute.For<IApnsService>(), certificate, devices,
            new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger), new StageTimeConfirmedRecipientFilter(bookmarks, _filterLogger));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sender.SendNotificationAsync(Notification()));
        devices.DidNotReceive().FindRecipientsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedApnsResponse_DoesNotPreventSendingToOtherDevices()
    {
        var devices = Repository([Device("one", null), Device("two", null)]);
        var apns = Substitute.For<IApnsService>();
        using var certificate = CreateCertificate();
        apns.SendPush(Arg.Any<ApplePush>(), certificate, true)
            .Returns(ApnsResponse.Error(default, "error"), ApnsResponse.Successful());
        var sender = Sender(apns, certificate, devices, new StageTimeConfirmedRecipientFilter(Substitute.For<IUserConcertBookmarkRepository>(), _filterLogger));

        await sender.SendNotificationAsync(Notification());

        await apns.Received(2).SendPush(Arg.Any<ApplePush>(), certificate, true);
    }

    [Fact]
    public async Task MixedResponses_UpdateOnlySuccessfulAndExpiredTokens_AndSaveOnce()
    {
        var oldLastUsed = Now.AddDays(-10);
        var futureExpiry = Now.AddDays(10);
        var successful = Device("successful", null);
        successful.LastUsedAt = oldLastUsed;
        successful.ExpiresAt = futureExpiry;
        var expired = Device("expired", null);
        expired.LastUsedAt = oldLastUsed;
        expired.ExpiresAt = futureExpiry;
        var failed = Device("failed", null);
        failed.LastUsedAt = oldLastUsed;
        failed.ExpiresAt = futureExpiry;
        var filtered = Device("filtered", "user", NotificationBookmarkStatuses.Empty);
        filtered.LastUsedAt = oldLastUsed;
        filtered.ExpiresAt = futureExpiry;
        var devices = Repository([successful, expired, failed, filtered]);
        var apns = Substitute.For<IApnsService>();
        using var certificate = CreateCertificate();
        using var cts = new CancellationTokenSource();
        apns.SendPush(Arg.Any<ApplePush>(), certificate, true).Returns(
            ApnsResponse.Successful(), ApnsResponse.Error(ApnsResponseReason.ExpiredToken, "Unregistered"), ApnsResponse.Error(default, "error"));
        var sender = Sender(apns, certificate, devices,
            new StageTimeConfirmedRecipientFilter(Substitute.For<IUserConcertBookmarkRepository>(), _filterLogger));

        await sender.SendNotificationAsync(Notification(), cancellationToken: cts.Token);

        Assert.Equal(Now, successful.LastUsedAt);
        Assert.Equal(futureExpiry, successful.ExpiresAt);
        Assert.Equal(oldLastUsed, expired.LastUsedAt);
        Assert.Equal(Now, expired.ExpiresAt);
        Assert.Equal(oldLastUsed, failed.LastUsedAt);
        Assert.Equal(futureExpiry, failed.ExpiresAt);
        Assert.Equal(oldLastUsed, filtered.LastUsedAt);
        Assert.Equal(futureExpiry, filtered.ExpiresAt);
        devices.Received(1).Update(successful);
        devices.Received(1).Update(expired);
        devices.DidNotReceive().Update(failed);
        devices.DidNotReceive().Update(filtered);
        await devices.Received(1).SaveChangesAsync(cts.Token);
        await apns.Received(3).SendPush(Arg.Any<ApplePush>(), certificate, true);
    }

    [Fact]
    public async Task ExpiredToken_IsSavedWithoutAnySuccessfulSend()
    {
        var expired = Device("expired", null);
        var devices = Repository([expired]);
        var apns = Substitute.For<IApnsService>();
        using var certificate = CreateCertificate();
        apns.SendPush(Arg.Any<ApplePush>(), certificate, true).Returns(ApnsResponse.Error(ApnsResponseReason.ExpiredToken, "Unregistered"));
        var sender = Sender(apns, certificate, devices,
            new StageTimeConfirmedRecipientFilter(Substitute.For<IUserConcertBookmarkRepository>(), _filterLogger));

        await sender.SendNotificationAsync(Notification());

        Assert.Equal(Now, expired.ExpiresAt);
        Assert.Null(expired.LastUsedAt);
        devices.Received(1).Update(expired);
        await devices.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task FailedAndFilteredDevices_DoNotUpdateOrSaveTokens()
    {
        var failed = Device("failed", null);
        var filtered = Device("filtered", "user", NotificationBookmarkStatuses.Empty);
        var devices = Repository([failed, filtered]);
        var apns = Substitute.For<IApnsService>();
        using var certificate = CreateCertificate();
        apns.SendPush(Arg.Any<ApplePush>(), certificate, true).Returns(ApnsResponse.Error(default, "error"));
        var sender = Sender(apns, certificate, devices,
            new StageTimeConfirmedRecipientFilter(Substitute.For<IUserConcertBookmarkRepository>(), _filterLogger));

        await sender.SendNotificationAsync(Notification());

        Assert.Null(failed.LastUsedAt);
        Assert.Null(failed.ExpiresAt);
        Assert.Null(filtered.LastUsedAt);
        Assert.Null(filtered.ExpiresAt);
        devices.DidNotReceive().Update(Arg.Any<DeviceTokenDo>());
        await devices.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await apns.Received(1).SendPush(Arg.Any<ApplePush>(), certificate, true);
    }

    [Fact]
    public void Registration_IncludesStageTimeFilter()
    {
        var services = new ServiceCollection();
        services.AddPushNotificationSender();

        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IPushNotificationRecipientFilter) &&
                                               descriptor.ImplementationType == typeof(StageTimeConfirmedRecipientFilter) &&
                                               descriptor.Lifetime == ServiceLifetime.Scoped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Registration_UsesRegisteredTimeProviderOrSystemTime(bool useCustomClock)
    {
        using var certificate = CreateCertificate();
        var certificatePath = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(certificatePath, certificate.Export(X509ContentType.Pfx));
            var device = Device("token", null);
            var devices = Repository([device]);
            var apns = Substitute.For<IApnsService>();
            apns.SendPush(Arg.Any<ApplePush>(), Arg.Any<X509Certificate2>(), true).Returns(ApnsResponse.Successful());
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(devices);
            services.AddSingleton(Substitute.For<IUserConcertBookmarkRepository>());
            services.AddPushNotificationSender(options => options.ApnsCertificatePath = certificatePath);
            services.AddSingleton(apns);
            if (useCustomClock)
                services.AddSingleton(Clock);
            await using var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var sender = scope.ServiceProvider.GetRequiredService<IPushNotificationSender>();
            var before = DateTimeOffset.UtcNow;

            await sender.SendNotificationAsync(Notification());

            if (useCustomClock)
                Assert.Equal(Now, device.LastUsedAt);
            else
                Assert.InRange(device.LastUsedAt!.Value, before, DateTimeOffset.UtcNow);
        }
        finally
        {
            File.Delete(certificatePath);
        }
    }

    [Fact]
    public async Task Cancellation_StopsBeforeSendingNextDevice()
    {
        var devices = Repository([Device("one", null), Device("two", null)]);
        var apns = Substitute.For<IApnsService>();
        using var certificate = CreateCertificate();
        using var cts = new CancellationTokenSource();
        apns.SendPush(Arg.Any<ApplePush>(), certificate, true).Returns(_ =>
        {
            cts.Cancel();
            return ApnsResponse.Successful();
        });
        var sender = Sender(apns, certificate, devices, new StageTimeConfirmedRecipientFilter(Substitute.For<IUserConcertBookmarkRepository>(), _filterLogger));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sender.SendNotificationAsync(Notification(), cancellationToken: cts.Token));
        await apns.Received(1).SendPush(Arg.Any<ApplePush>(), certificate, true);
    }

    private static PushNotificationSender Sender(IApnsService apns, X509Certificate2 certificate,
        IDeviceTokenRepository devices, params IPushNotificationRecipientFilter[] filters) =>
        new(apns, certificate, devices, filters, NullLogger<PushNotificationSender>.Instance, Clock);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static IDeviceTokenRepository Repository(DeviceTokenDo[] registrations)
    {
        var repository = Substitute.For<IDeviceTokenRepository>();
        repository.FindRecipientsAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call => Stream(registrations.Where(d => d.Platform == call.ArgAt<string>(0) &&
                (call.ArgAt<string?>(1) is null || d.UserId == call.ArgAt<string?>(1)))));
        return repository;
    }

    private static async IAsyncEnumerable<DeviceTokenDo> Stream(IEnumerable<DeviceTokenDo> registrations)
    {
        foreach (var registration in registrations)
        {
            await Task.Yield();
            yield return registration;
        }
    }

    private static DeviceTokenDo Device(string token, string? userId, NotificationBookmarkStatuses statuses = NotificationBookmarkStatuses.All) =>
        new() { Token = token, Platform = DeviceTokenDo.PlatformApple, UserId = userId, MainStageTimeUpdatesStatus = statuses };

    private static StageTimeConfirmedNotification Notification() => new()
    {
        ConcertId = "concert", CityName = "City", CountryName = "Country", MainStageTime = new DateTime(2026, 1, 1), TimeZone = TimeZoneInfo.Utc
    };

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}


