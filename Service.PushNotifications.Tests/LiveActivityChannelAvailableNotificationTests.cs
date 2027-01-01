using System.Text.Json;
using Database.Users.DataObjects;
using dotAPNS;
using Microsoft.Extensions.Logging.Abstractions;
using Service.PushNotifications.Notifications;
using Service.PushNotifications.Notifications.RecipientFilters;
using Xunit;

namespace Service.PushNotifications.Tests;

public class LiveActivityChannelAvailableNotificationTests
{
    [Fact]
    public async Task ChannelAnnouncement_IsSilentAndAvailableToEveryDevice()
    {
        var notification = new LiveActivityChannelAvailableNotification("concert", "dGVzdA==");
        var message = notification.GetApnsMessagePayload();
        Assert.Equal(ApplePushType.Background, message.Type);
        Assert.True(message.IsContentAvailable);
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(message.GeneratePayload()));
        Assert.Equal("concert", payload.RootElement.GetProperty("concertId").GetString());
        Assert.Equal("dGVzdA==", payload.RootElement.GetProperty("broadcastChannelId").GetString());
        Assert.Equal(1, payload.RootElement.GetProperty("aps").GetProperty("content-available").GetInt32());

        var filter = new LiveActivityChannelAvailableRecipientFilter(NullLogger<LiveActivityChannelAvailableRecipientFilter>.Instance);
        var device = new DeviceTokenDo { Platform = DeviceTokenDo.PlatformApple, Token = "device", UserId = "user", ReceiveConcertReminders = false };
        Assert.True(await ((IPushNotificationRecipientFilter)filter).CanReceiveAsync(notification, device, CancellationToken.None));
    }
}

