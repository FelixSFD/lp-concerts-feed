using System.Configuration;
using Amazon.DynamoDBv2.DataModel;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Common.Contracts.Generated.Models;
using LPCalendar.DataStructure.Entities;

namespace Server.Api.Services;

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
            endpoint.ConcertRemindersStatusStrings = request.ConcertRemindersStatus.Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).ToArray();
        if (request.MainStageTimeUpdatesStatus != null)
            endpoint.MainStageTimeUpdatesStatusStrings = request.MainStageTimeUpdatesStatus.Where(s => !string.IsNullOrEmpty(s)).Select(s => s!).ToArray();

        await dynamoDb.SaveAsync(endpoint, new SaveConfig { OverrideTableName = tableName }, cancellationToken);

        // A device can change users, producing a new hash key; remove its old associations.
        var search = dynamoDb.QueryAsync<NotificationUserEndpoint>(endpoint.EndpointArn,
            new QueryConfig { OverrideTableName = tableName, IndexName = NotificationUserEndpoint.EndpointArnIndex });
        var existing = await search.GetRemainingAsync(cancellationToken);
        foreach (var oldEndpoint in existing.Where(item => item.UserId != endpoint.UserId))
            await dynamoDb.DeleteAsync(oldEndpoint, new DeleteConfig { OverrideTableName = tableName }, cancellationToken);
    }
}

