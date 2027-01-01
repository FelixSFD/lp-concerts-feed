using Database.Tours.DataObjects;
using LPCalendar.DataStructure.Tours;

namespace Service.PushNotifications;

internal static class DoMapper
{
    public static ConcertLiveStatusBo ToBo(this ConcertLiveStatusDo dataObject) => new()
    {
        ConcertId = dataObject.ConcertId,
        Status = dataObject.Status.ToBo(),
        CurrentSongTitle = dataObject.CurrentSongTitle,
        CurrentSongCount = dataObject.CurrentSongCount,
        ExpectedSongCount = dataObject.ExpectedSongCount,
        BroadcastChannelId = dataObject.BroadcastChannelId,
        Revision = dataObject.Revision,
        UpdatedAt = dataObject.UpdatedAt
    };

    public static ConcertLiveStatusBo ToBo(this ConcertLiveStatusEventDo dataObject, string? broadcastChannelId = null) => new()
    {
        ConcertId = dataObject.ConcertId,
        Status = dataObject.Status.ToBo(),
        CurrentSongTitle = dataObject.CurrentSongTitle,
        CurrentSongCount = dataObject.CurrentSongCount,
        ExpectedSongCount = dataObject.ExpectedSongCount,
        BroadcastChannelId = broadcastChannelId,
        Revision = dataObject.Revision,
        UpdatedAt = dataObject.CreatedAt
    };

    private static ConcertLivePhaseBo ToBo(this ConcertLivePhase status) => status switch
    {
        ConcertLivePhase.Planned => ConcertLivePhaseBo.Planned,
        ConcertLivePhase.Running => ConcertLivePhaseBo.Running,
        ConcertLivePhase.Paused => ConcertLivePhaseBo.Paused,
        ConcertLivePhase.Finished => ConcertLivePhaseBo.Finished,
        ConcertLivePhase.Cancelled => ConcertLivePhaseBo.Cancelled,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };
}
