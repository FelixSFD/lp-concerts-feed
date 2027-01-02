using System;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Common.Contracts.Generated.Models;
using Microsoft.AspNetCore.Mvc;
using Server.Api.Controllers;
using Xunit;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace DataStructure.Tests;

public class PushEndpointApiTests
{
    [Fact]
    public async Task Controller_UsesV3RouteAndRejectsInvalidInput()
    {
        Assert.Equal("v3/notifications/push", typeof(PushNotificationsController).GetCustomAttribute<RouteAttribute>()!.Template);
        Assert.NotNull(typeof(PushNotificationsController).GetMethod(nameof(PushNotificationsController.RegisterPushEndpoint))!.GetCustomAttribute<HttpPutAttribute>());
        var controller = new PushNotificationsController(null!, null!);
        Assert.IsType<BadRequestResult>(await controller.RegisterLiveActivityStartToken(
            new RegisterLiveActivityStartTokenRequestDto { DeviceToken = " " }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = " " }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ConcertRemindersStatus = [(ReminderStatus)999] }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", MainStageTimeUpdatesStatus = [(StageStatus)999] }, CancellationToken.None));
        Assert.IsType<BadRequestResult>(await controller.RegisterPushEndpoint(
            new RegisterPushEndpointRequestDto { DeviceToken = "token", ReceiveConcertReminders = null }, CancellationToken.None));
    }

    [Fact]
    public void GeneratedDto_DeserializesDefaultsAndEnumStatusItems()
    {
        var request = JsonSerializer.Deserialize<RegisterPushEndpointRequestDto>(
            "{\"deviceToken\":\"token\",\"concertRemindersStatus\":[\"None\",\"Bookmarked\",\"Attending\"],\"mainStageTimeUpdatesStatus\":[\"Attending\"],\"receiveMainStageTimeUpdates\":false}",
            JsonOptions())!;

        Assert.Equal("token", request.DeviceToken);
        Assert.True(request.ReceiveConcertReminders);
        Assert.False(request.ReceiveMainStageTimeUpdates);
        Assert.True(request.ReceiveSetlistSongPremiereAlerts);
        Assert.Equal(new[] { ReminderStatus.None, ReminderStatus.Bookmarked, ReminderStatus.Attending }, request.ConcertRemindersStatus);
        Assert.Equal(new[] { StageStatus.Attending }, request.MainStageTimeUpdatesStatus);
    }

    [Theory]
    [InlineData("concertRemindersStatus", "\"invalid\"")]
    [InlineData("concertRemindersStatus", "null")]
    [InlineData("concertRemindersStatus", "1")]
    [InlineData("mainStageTimeUpdatesStatus", "\"invalid\"")]
    [InlineData("mainStageTimeUpdatesStatus", "null")]
    [InlineData("mainStageTimeUpdatesStatus", "1")]
    public void GeneratedDto_RejectsInvalidEnumItems(string property, string value)
    {
        var json = $"{{\"deviceToken\":\"token\",\"{property}\":[{value}]}}";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<RegisterPushEndpointRequestDto>(json, JsonOptions()));
    }

    private static JsonSerializerOptions JsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter<ReminderStatus>(allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter<StageStatus>(allowIntegerValues: false));
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }

}

