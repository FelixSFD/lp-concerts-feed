using System.Text;
using Common.Contracts.Generated.Models;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Service.PushNotifications;

namespace Database.Users.Tests.Repositories;

/// <summary>MySQL integration tests for device token registrations.</summary>
public class SqlDeviceTokenRepositoryTests : UsersDbIntegrationTestsBase
{
    /// <summary>Re-registration replaces preferences and ownership without losing timestamps.</summary>
    [Fact]
    public async Task Register_ReplacesOwnerAndPreferencesButPreservesIdentityAndUsage()
    {
        var used = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var repository = new SqlDeviceTokenRepository(DbContext);
        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "iOS" });
        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "iOS" });
        DbContext.ChangeTracker.Clear();
        var first = await DbContext.DeviceTokens.SingleAsync();
        Assert.Null(first.UserId);
        Assert.Equal(NotificationBookmarkStatuses.All, first.ConcertRemindersStatus);
        var id = first.Id;
        var created = first.CreatedAt;
        first.LastUsedAt = used;
        await DbContext.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();

        await RegisterAsync(repository, new DeviceTokenDo
        {
            Token = "abc", Platform = "iOS", UserId = "owner", ReceiveConcertReminders = false,
            ConcertRemindersStatus = NotificationBookmarkStatuses.Empty,
            MainStageTimeUpdatesStatus = NotificationBookmarkStatuses.Attending
        });
        var updated = await DbContext.DeviceTokens.AsNoTracking().SingleAsync();
        Assert.Equal(id, updated.Id);
        Assert.Equal(created, updated.CreatedAt);
        Assert.Equal(used, updated.LastUsedAt);
        Assert.NotNull(updated.UpdatedAt);
        Assert.Equal("owner", updated.UserId);
        Assert.False(updated.ReceiveConcertReminders);
        Assert.Equal(NotificationBookmarkStatuses.Empty, updated.ConcertRemindersStatus);
        Assert.Equal(NotificationBookmarkStatuses.Attending, updated.MainStageTimeUpdatesStatus);

        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "iOS", UserId = null });
        Assert.Null((await DbContext.DeviceTokens.AsNoTracking().SingleAsync()).UserId);
    }

    /// <summary>A user can register multiple devices and change one without affecting the others.</summary>
    [Fact]
    public async Task Register_SameUserWithDifferentTokensKeepsBothDevices()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "iOS", Token = "device-1", UserId = "owner" });
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "iOS", Token = "device-2", UserId = "owner" });
        await RegisterAsync(repository, new DeviceTokenDo
        {
            Platform = "iOS", Token = "device-1", UserId = "owner", ReceiveConcertReminders = false
        });

        var devices = await DbContext.DeviceTokens.AsNoTracking().ToArrayAsync();
        Assert.Equal(2, devices.Length);
        Assert.All(devices, d => Assert.Equal("owner", d.UserId));
        Assert.False(devices.Single(d => d.Token == "device-1").ReceiveConcertReminders);
        Assert.True(devices.Single(d => d.Token == "device-2").ReceiveConcertReminders);
    }

    /// <summary>Recipient queries select the requested platform and optionally one user.</summary>
    [Fact]
    public async Task FindRecipients_FiltersPlatformAndOptionalUser()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        foreach (var device in new[]
                 {
                     new DeviceTokenDo { Platform = "iOS", Token = "anonymous" },
                     new DeviceTokenDo { Platform = "iOS", Token = "one", UserId = "owner" },
                     new DeviceTokenDo { Platform = "iOS", Token = "two", UserId = "owner" },
                     new DeviceTokenDo { Platform = "iOS", Token = "other", UserId = "other" },
                     new DeviceTokenDo { Platform = "iOS", Token = "case-user", UserId = "OWNER" },
                     new DeviceTokenDo { Platform = "Android", Token = "android", UserId = "owner" },
                     new DeviceTokenDo { Platform = "ios", Token = "lowercase", UserId = "owner" }
                 })
            await RegisterAsync(repository, device);

        var all = new List<string>();
        await foreach (var device in repository.FindRecipientsAsync("iOS")) all.Add(device.Token);
        var owner = new List<string>();
        await foreach (var device in repository.FindRecipientsAsync("iOS", "owner")) owner.Add(device.Token);
        Assert.Equal(new[] { "anonymous", "case-user", "one", "other", "two" }, all.Order());
        Assert.Equal(new[] { "one", "two" }, owner.Order());
    }

    /// <summary>The base CRUD methods work and registration updates do not overwrite concurrent usage.</summary>
    [Fact]
    public async Task Repository_BaseCrudPreservesConcurrentUsage()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        var device = new DeviceTokenDo { Platform = "iOS", Token = "device" };
        repository.Add(device);
        await repository.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        var loaded = (await repository.GetByPrimaryKeyAsync(device.Id))!;

        var options = new DbContextOptionsBuilder<UsersDbContext>().UseMySQL(DbContext.Database.GetConnectionString()!).Options;
        await using var other = new UsersDbContext(options);
        var used = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var otherDevice = await other.DeviceTokens.SingleAsync();
        otherDevice.LastUsedAt = used;
        await other.SaveChangesAsync();

        loaded.UserId = "owner";
        repository.Update(loaded);
        await repository.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        var updated = (await repository.GetByPrimaryKeyAsync(device.Id))!;
        Assert.Equal(used, updated.LastUsedAt);
        Assert.Equal("owner", updated.UserId);

        updated.LastUsedAt = used.AddDays(1);
        repository.Update(updated);
        await repository.SaveChangesAsync();
        DbContext.ChangeTracker.Clear();
        var final = (await repository.GetByPrimaryKeyAsync(device.Id))!;
        Assert.Equal(used.AddDays(1), final.LastUsedAt);
        repository.Delete(final);
        await repository.SaveChangesAsync();
        Assert.Empty(await DbContext.DeviceTokens.ToArrayAsync());
    }

    /// <summary>A duplicate ID for a different token is not mistaken for a concurrent registration.</summary>
    [Fact]
    public async Task Register_DuplicateIdForDifferentTokenFails()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        await RegisterAsync(repository, new DeviceTokenDo { Id = "same-id", Platform = "iOS", Token = "device-1" });
        DbContext.ChangeTracker.Clear();
        await Assert.ThrowsAsync<DbUpdateException>(() => RegisterAsync(repository,
            new DeviceTokenDo { Id = "same-id", Platform = "iOS", Token = "device-2" }));
        Assert.Equal(1, await DbContext.DeviceTokens.CountAsync());
    }

    /// <summary>Token and platform identity is case-sensitive and includes trailing spaces.</summary>
    [Fact]
    public async Task Register_UsesExactPlatformAndToken()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        foreach (var (platform, token) in new[] { ("iOS", "abc"), ("iOS", "ABC"), ("iOS", "abc "), ("ios", "abc") })
            await RegisterAsync(repository, new DeviceTokenDo { Token = token, Platform = platform });
        var longToken = new string('é', DeviceTokenDo.DeviceTokenMaxLength);
        await RegisterAsync(repository, new DeviceTokenDo { Token = longToken, Platform = "iOS" });
        Assert.Equal(5, await DbContext.DeviceTokens.CountAsync());
        Assert.Equal(longToken, (await DbContext.DeviceTokens.AsNoTracking().SingleAsync(d => d.Token == longToken)).Token);
    }

    /// <summary>Upgrading an existing binary platform preserves registrations and exact comparisons.</summary>
    [Fact]
    public async Task Migration_PreservesExistingPlatformAndExactIdentity()
    {
        await DbContext.Database.ExecuteSqlRawAsync("DROP TABLE `CalendarSubscription`, `DeviceToken`, `User`");
        var migrator = DbContext.Database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261206101629_AddDeviceTokens");
        var token = Encoding.UTF8.GetBytes("abc");
        var platform = Encoding.UTF8.GetBytes("iOS");
        var now = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await DbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO `DeviceToken` (`Id`, `Token`, `Platform`, `UserId`, `ReceiveConcertReminders`,
                `ConcertRemindersStatus`, `ReceiveMainStageTimeUpdates`, `MainStageTimeUpdatesStatus`,
                `ReceiveSetlistSongPremiereAlerts`, `CreatedAt`)
            VALUES ({"original"}, {token}, {platform}, {"owner"}, {true}, {7}, {true}, {7}, {true}, {now})
            """);

        await migrator.MigrateAsync();
        var stored = await DbContext.DeviceTokens.AsNoTracking().SingleAsync();
        Assert.Equal("iOS", stored.Platform);
        Assert.Equal("abc", stored.Token);
        Assert.Equal("owner", stored.UserId);
        var repository = new SqlDeviceTokenRepository(DbContext);
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "iOS", Token = "abc", UserId = "new-owner" });
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "ios", Token = "abc" });
        var devices = await DbContext.DeviceTokens.AsNoTracking().ToArrayAsync();
        Assert.Equal(2, devices.Length);
        Assert.Equal("new-owner", devices.Single(d => d.Id == "original").UserId);
    }

    /// <summary>Simultaneous registrations for the same token produce one row.</summary>
    [Fact]
    public async Task Register_ConcurrentCallsAreAtomic()
    {
        var options = new DbContextOptionsBuilder<UsersDbContext>().UseMySQL(DbContext.Database.GetConnectionString()!).Options;
        await Task.WhenAll(Enumerable.Range(0, 12).Select(async i =>
        {
            await using var context = new UsersDbContext(options);
            await new PushEndpointService(new SqlDeviceTokenRepository(context)).RegisterAsync(
                new RegisterPushEndpointRequestDto { DeviceToken = "same-token", UserId = $"user-{i}" }, CancellationToken.None);
        }));
        Assert.Equal(1, await DbContext.DeviceTokens.CountAsync());
        Assert.StartsWith("user-", (await DbContext.DeviceTokens.SingleAsync()).UserId);

        await Task.WhenAll(Enumerable.Range(0, 12).Select(async i =>
        {
            await using var context = new UsersDbContext(options);
            await new PushEndpointService(new SqlDeviceTokenRepository(context)).RegisterAsync(
                new RegisterPushEndpointRequestDto { DeviceToken = $"device-{i}", UserId = "same-user" }, CancellationToken.None);
        }));
        Assert.Equal(12, await DbContext.DeviceTokens.CountAsync(d => d.UserId == "same-user"));
    }

    private static async Task RegisterAsync(IDeviceTokenRepository repository, DeviceTokenDo requested)
    {
        var existing = await repository.FindByTokenAsync(requested.Platform, requested.Token);
        if (existing is null && await repository.TryAddAsync(requested)) return;
        existing ??= await repository.FindByTokenAsync(requested.Platform, requested.Token)
            ?? throw new InvalidOperationException("Concurrent registration not found.");
        existing.UserId = requested.UserId;
        existing.ReceiveConcertReminders = requested.ReceiveConcertReminders;
        existing.ConcertRemindersStatus = requested.ConcertRemindersStatus;
        existing.ReceiveMainStageTimeUpdates = requested.ReceiveMainStageTimeUpdates;
        existing.MainStageTimeUpdatesStatus = requested.MainStageTimeUpdatesStatus;
        existing.ReceiveSetlistSongPremiereAlerts = requested.ReceiveSetlistSongPremiereAlerts;
        repository.Update(existing);
        await repository.SaveChangesAsync();
    }
}


