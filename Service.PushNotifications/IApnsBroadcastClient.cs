using LPCalendar.DataStructure.Tours;

namespace Service.PushNotifications;

internal interface IApnsBroadcastClient
{
    /// <summary>Creates a channel retaining the most recent deferred message.</summary>
    Task<string> CreateChannelAsync(CancellationToken cancellationToken = default);

    /// <summary>Sends a Live Activity snapshot to all subscribers of a channel.</summary>
    Task SendAsync(string channelId, ConcertLiveStatusBo status, DateTimeOffset timestamp,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a channel after its final update has been accepted by APNs.</summary>
    Task DeleteChannelAsync(string channelId, CancellationToken cancellationToken = default);
}