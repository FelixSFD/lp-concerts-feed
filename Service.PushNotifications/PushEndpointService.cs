using System.Configuration;
using Amazon.DynamoDBv2.DataModel;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Common.Contracts.Generated.Models;
using LPCalendar.DataStructure;
using LPCalendar.DataStructure.Entities;
using Microsoft.Extensions.Configuration;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace Service.PushNotifications;

/// <summary>Registers SNS endpoints and maintains their DynamoDB user associations.</summary>
public class PushEndpointService(
    IAmazonSimpleNotificationService sns,
    IDynamoDBContext dynamoDb,
    IConfiguration configuration,
    TimeProvider timeProvider)
{
    /// <summary>Registers or updates a device and removes associations with other users.</summary>
    public async Task RegisterAsync(RegisterPushEndpointRequestDto request, CancellationToken cancellationToken)
    {
        var applicationArn = configuration["PushNotifications:PlatformApplicationArn"];
        var tableName = configuration["PushNotifications:NotificationRegistrationsTableName"];
        if (string.IsNullOrWhiteSpace(applicationArn) || string.IsNullOrWhiteSpace(tableName))
            throw new ConfigurationErrorsException("PushNotifications:PlatformApplicationArn and PushNotifications:NotificationRegistrationsTableName must be configured.");

        var response = await sns.CreatePlatformEndpointAsync(new CreatePlatformEndpointRequest
        {
            PlatformApplicationArn = applicationArn,
            Token = request.DeviceToken
        }, cancellationToken);

        var endpoint = new NotificationUserEndpoint
        {
            UserId = request.UserId ?? NotificationUserEndpoint.NoUser,
            EndpointArn = response.EndpointArn,
            LastChange = timeProvider.GetUtcNow(),
            ReceiveConcertReminders = request.ReceiveConcertReminders.GetValueOrDefault(true),
            ReceiveMainStageTimeUpdates = request.ReceiveMainStageTimeUpdates.GetValueOrDefault(true),
            ReceiveSetlistSongPremiereAlerts = request.ReceiveSetlistSongPremiereAlerts.GetValueOrDefault(true)
        };
        if (request.ConcertRemindersStatus != null)
            endpoint.ConcertRemindersStatus = request.ConcertRemindersStatus.Select(status => status switch
            {
                ReminderStatus.None => ConcertBookmark.BookmarkStatus.None,
                ReminderStatus.Bookmarked => ConcertBookmark.BookmarkStatus.Bookmarked,
                ReminderStatus.Attending => ConcertBookmark.BookmarkStatus.Attending,
                _ => throw new ArgumentOutOfRangeException(nameof(request), status, "Invalid concert reminder status.")
            }).ToArray();
        if (request.MainStageTimeUpdatesStatus != null)
            endpoint.MainStageTimeUpdatesStatus = request.MainStageTimeUpdatesStatus.Select(status => status switch
            {
                StageStatus.None => ConcertBookmark.BookmarkStatus.None,
                StageStatus.Bookmarked => ConcertBookmark.BookmarkStatus.Bookmarked,
                StageStatus.Attending => ConcertBookmark.BookmarkStatus.Attending,
                _ => throw new ArgumentOutOfRangeException(nameof(request), status, "Invalid stage time update status.")
            }).ToArray();

        await dynamoDb.SaveAsync(endpoint, new SaveConfig { OverrideTableName = tableName }, cancellationToken);

        // A device can change users, producing a new hash key; remove its old associations.
        var search = dynamoDb.QueryAsync<NotificationUserEndpoint>(endpoint.EndpointArn,
            new QueryConfig { OverrideTableName = tableName, IndexName = NotificationUserEndpoint.EndpointArnIndex });
        var existing = await search.GetRemainingAsync(cancellationToken);
        foreach (var oldEndpoint in existing.Where(item => item.UserId != endpoint.UserId))
            await dynamoDb.DeleteAsync(oldEndpoint, new DeleteConfig { OverrideTableName = tableName }, cancellationToken);
    }
}


