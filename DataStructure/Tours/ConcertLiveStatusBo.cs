namespace LPCalendar.DataStructure.Tours;

/// <summary>Reported lifecycle phase of a live concert.</summary>
public enum ConcertLivePhaseBo
{
    Planned,
    Running,
    Paused,
    Finished,
    Cancelled
}

/// <summary>A concert's latest explicitly reported live status.</summary>
public sealed class ConcertLiveStatusBo
{
    public required string ConcertId { get; set; }
    public ConcertLivePhaseBo Status { get; set; }
    public string? CurrentSongTitle { get; set; }
    public uint? CurrentSongCount { get; set; }
    public uint? ExpectedSongCount { get; set; }
    /// <summary>APNs broadcast channel identifier, if a channel has been created.</summary>
    public string? BroadcastChannelId { get; set; }
    public long Revision { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Input for recording a concert's next live-status revision.</summary>
public sealed class UpdateConcertLiveStatusBo
{
    public required string ConcertId { get; set; }
    public long Revision { get; set; }
    public ConcertLivePhaseBo Status { get; set; }
    public string? CurrentSongTitle { get; set; }
    public uint? CurrentSongCount { get; set; }
    public uint? ExpectedSongCount { get; set; }
}

