using Common.Contracts.Generated.Models;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using Microsoft.EntityFrameworkCore;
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
        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "Apple" });
        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "Apple" });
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
            Token = "abc", Platform = "Apple", UserId = "owner", ReceiveConcertReminders = false,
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

        await RegisterAsync(repository, new DeviceTokenDo { Token = "abc", Platform = "Apple", UserId = null });
        Assert.Null((await DbContext.DeviceTokens.AsNoTracking().SingleAsync()).UserId);
    }

    /// <summary>A user can register multiple devices and change one without affecting the others.</summary>
    [Fact]
    public async Task Register_SameUserWithDifferentTokensKeepsBothDevices()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "Apple", Token = "device-1", UserId = "owner" });
        await RegisterAsync(repository, new DeviceTokenDo { Platform = "Apple", Token = "device-2", UserId = "owner" });
        await RegisterAsync(repository, new DeviceTokenDo
        {
            Platform = "Apple", Token = "device-1", UserId = "owner", ReceiveConcertReminders = false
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
                     new DeviceTokenDo { Platform = "Apple", Token = "anonymous" },
                     new DeviceTokenDo { Platform = "Apple", Token = "one", UserId = "owner" },
                     new DeviceTokenDo { Platform = "Apple", Token = "two", UserId = "owner" },
                     new DeviceTokenDo { Platform = "Apple", Token = "other", UserId = "other" },
                     new DeviceTokenDo { Platform = "Apple", Token = "case-user", UserId = "OWNER" },
                     new DeviceTokenDo { Platform = "Android", Token = "android", UserId = "owner" },
                     new DeviceTokenDo { Platform = "apple", Token = "lowercase", UserId = "owner" }
                 })
            await RegisterAsync(repository, device);

        var all = new List<string>();
        await foreach (var device in repository.FindRecipientsAsync("Apple")) all.Add(device.Token);
        var owner = new List<string>();
        await foreach (var device in repository.FindRecipientsAsync("Apple", "owner")) owner.Add(device.Token);
        Assert.Equal(["anonymous", "case-user", "one", "other", "two"], all.Order());
        Assert.Equal(["one", "two"], owner.Order());
    }

    /// <summary>The base CRUD methods work and registration updates do not overwrite concurrent usage.</summary>
    [Fact]
    public async Task Repository_BaseCrudPreservesConcurrentUsage()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        var device = new DeviceTokenDo { Platform = "Apple", Token = "device" };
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
        await RegisterAsync(repository, new DeviceTokenDo { Id = "same-id", Platform = "Apple", Token = "device-1" });
        DbContext.ChangeTracker.Clear();
        await Assert.ThrowsAsync<DbUpdateException>(() => RegisterAsync(repository,
            new DeviceTokenDo { Id = "same-id", Platform = "Apple", Token = "device-2" }));
        Assert.Equal(1, await DbContext.DeviceTokens.CountAsync());
    }

    /// <summary>Tokens compare exactly, while platform identity follows the database's case-insensitive collation.</summary>
    [Fact]
    public async Task Register_UsesExactTokenAndCaseInsensitivePlatform()
    {
        var repository = new SqlDeviceTokenRepository(DbContext);
        foreach (var (platform, token) in new[] { ("Apple", "abc"), ("Apple", "ABC"), ("Apple", "abc "), ("apple", "abc") })
            await RegisterAsync(repository, new DeviceTokenDo { Token = token, Platform = platform });
        var longToken = new string('é', DeviceTokenDo.DeviceTokenMaxLength);
        await RegisterAsync(repository, new DeviceTokenDo { Token = longToken, Platform = "Apple" });
        var devices = await DbContext.DeviceTokens.AsNoTracking().ToArrayAsync();
        Assert.Equal(4, devices.Length);
        Assert.Contains(devices, d => d.Platform == "Apple" && d.Token == "abc");
        Assert.Contains(devices, d => d.Platform == "Apple" && d.Token == "ABC");
        Assert.Contains(devices, d => d.Platform == "Apple" && d.Token == "abc ");
        Assert.Equal(longToken, (await DbContext.DeviceTokens.AsNoTracking().SingleAsync(d => d.Token == longToken)).Token);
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


