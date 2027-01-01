using dotAPNS;
using LPCalendar.DataStructure.Tours;

namespace Service.PushNotifications;

/// <summary>Transport for an ActivityKit status update or end event.</summary>
public interface ILiveActivityApnsSender
{
    /// <summary>Sends a snapshot to the specified ActivityKit token and returns the APNs response.</summary>
    Task<ApnsResponse> SendAsync(string activityToken, ConcertLiveStatusBo status,
        DateTimeOffset timestamp, bool sandbox, CancellationToken cancellationToken = default);
}
