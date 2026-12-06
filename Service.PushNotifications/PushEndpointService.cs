using Common.Contracts.Generated.Models;
using Database.Users.DataObjects;
using Database.Users.Repositories;
using ReminderStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.ConcertRemindersStatusEnum;
using StageStatus = Common.Contracts.Generated.Models.RegisterPushEndpointRequestDto.MainStageTimeUpdatesStatusEnum;

namespace Service.PushNotifications;

/// <summary>Registers APNs device tokens and their notification preferences.</summary>
public class PushEndpointService(IDeviceTokenRepository repository)
{
    /// <summary>Registers or updates a device, replacing its previous user association.</summary>
    public async Task RegisterAsync(RegisterPushEndpointRequestDto request, CancellationToken cancellationToken)
    {
        var endpoint = new DeviceTokenDo
        {
            UserId = request.UserId,
            Token = request.DeviceToken,
            Platform = DeviceTokenDo.PlatformApple,
            UpdatedAt = DateTimeOffset.UtcNow,
            ReceiveConcertReminders = request.ReceiveConcertReminders.GetValueOrDefault(true),
            ReceiveMainStageTimeUpdates = request.ReceiveMainStageTimeUpdates.GetValueOrDefault(true),
            ReceiveSetlistSongPremiereAlerts = request.ReceiveSetlistSongPremiereAlerts.GetValueOrDefault(true)
        };
        if (request.ConcertRemindersStatus != null)
            endpoint.ConcertRemindersStatus = request.ConcertRemindersStatus.Aggregate(NotificationBookmarkStatuses.Empty, (selected, status) => selected | (status switch
            {
                ReminderStatus.None => NotificationBookmarkStatuses.None,
                ReminderStatus.Bookmarked => NotificationBookmarkStatuses.Bookmarked,
                ReminderStatus.Attending => NotificationBookmarkStatuses.Attending,
                _ => throw new ArgumentOutOfRangeException(nameof(request), status, "Invalid concert reminder status.")
            }));
        if (request.MainStageTimeUpdatesStatus != null)
            endpoint.MainStageTimeUpdatesStatus = request.MainStageTimeUpdatesStatus.Aggregate(NotificationBookmarkStatuses.Empty, (selected, status) => selected | (status switch
            {
                StageStatus.None => NotificationBookmarkStatuses.None,
                StageStatus.Bookmarked => NotificationBookmarkStatuses.Bookmarked,
                StageStatus.Attending => NotificationBookmarkStatuses.Attending,
                _ => throw new ArgumentOutOfRangeException(nameof(request), status, "Invalid stage time update status.")
            }));

        var existing = await repository.FindByTokenAsync(endpoint.Platform, endpoint.Token, cancellationToken);
        if (existing is null)
        {
            if (await repository.TryAddAsync(endpoint, cancellationToken)) return;

            // A concurrent request inserted this token after our lookup.
            existing = await repository.FindByTokenAsync(endpoint.Platform, endpoint.Token, cancellationToken)
                ?? throw new InvalidOperationException("The concurrently registered device could not be found.");
        }

        existing.UserId = endpoint.UserId;
        existing.ReceiveConcertReminders = endpoint.ReceiveConcertReminders;
        existing.ConcertRemindersStatus = endpoint.ConcertRemindersStatus;
        existing.ReceiveMainStageTimeUpdates = endpoint.ReceiveMainStageTimeUpdates;
        existing.MainStageTimeUpdatesStatus = endpoint.MainStageTimeUpdatesStatus;
        existing.ReceiveSetlistSongPremiereAlerts = endpoint.ReceiveSetlistSongPremiereAlerts;
        repository.Update(existing);
        await repository.SaveChangesAsync(cancellationToken);
    }
}


