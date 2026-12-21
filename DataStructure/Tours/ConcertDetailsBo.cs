using LPCalendar.DataStructure.Tours.Locations;

namespace LPCalendar.DataStructure.Tours;

/// <summary>
/// Detailed information about a concert
/// </summary>
public class ConcertDetailsBo
{
    /// <summary>
    /// Unique ID of the concert
    /// </summary>
    public required string Id { get; set; }
    
    /// <summary>
    /// Type of the concert
    /// </summary>
    public required ConcertTypeBo ConcertType { get; set; }
    
    /// <summary>
    /// Information about the tour where this concert was played
    /// </summary>
    public TourBo? Tour { get; set; }
    
    /// <summary>
    /// Information about the leg in the <see cref="Tour"/>
    /// </summary>
    public TourLegBo? TourLeg { get; set; }

    /// <summary>
    /// Field to override the automatically generated title for this concert. Will only be used if it's not null
    /// </summary>
    public string? CustomTitle { get; set; }
    
    /// <summary>
    /// Information about the venue where this concert was played.
    /// This also contains the city and country.
    /// </summary>
    public required VenueWithDetailsBo Venue { get; set; }

    /// <summary>
    /// Start time as published on the ticket. This might not be the actual time when Linkin Park will be on stage.
    /// Detailed schedules are published closer to the concert.
    /// </summary>
    public DateTimeOffset PostedStartTime { get; set; }
    
    /// <summary>
    /// True if the <see cref="PostedStartTime"/> is a placeholder. This usually is the case for old concerts where we never tracked the times.
    /// </summary>
    public bool TimeIsPlaceholder { get; set; }
    
    /// <summary>
    /// Time in the venue's timezone when Linkin Park will be on stage
    /// </summary>
    public DateTimeOffset? MainStageTime { get; set; }
    
    /// <summary>
    /// Time in the venue's timezone when the doors will open
    /// </summary>
    public DateTimeOffset? DoorsTime { get; set; }
    
    /// <summary>
    /// Time in the venue's timezone when the LPU Early Entry will start
    /// </summary>
    public DateTimeOffset? LpuEarlyEntryTime { get; set; }
    
    /// <summary>
    /// true, if LPU early entry has been confirmed for this concert
    /// </summary>
    public bool LpuEarlyEntryConfirmed { get; set; }
    
    /// <summary>
    /// Expected duration of the set in minutes
    /// </summary>
    public uint ExpectedSetDurationMinutes { get; set; }
    
    /// <summary>
    /// Expected duration of the set as a TimeSpan
    /// </summary>
    /// <seealso cref="ExpectedSetDurationMinutes"/>
    public TimeSpan ExpectedSetDuration => TimeSpan.FromMinutes(ExpectedSetDurationMinutes);
    
    /// <summary>
    /// Name of the file in the S3 bucket that contains the official schedule for this concert
    /// </summary>
    public string? ScheduleImageFile { get; set; }
    
    /// <summary>
    /// Time when this concert was deleted
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>
    /// Status of this concert
    /// </summary>
    public ConcertDto.ConcertStatusValue Status { get; set; }
    
    /// <summary>
    /// URL to the concert page on Linkinpedia.
    /// </summary>
    public string? LinkinpediaUrl { get; set; }

    /// <summary>
    /// Either the <see cref="MainStageTime"/> or if it is null, the <see cref="PostedStartTime"/> instead.
    /// </summary>
    public DateTimeOffset ComputedStartTime => MainStageTime ?? PostedStartTime;
    
    /// <summary>
    /// The expected end time of the concert, calculated from the <see cref="ComputedStartTime"/> and the <see cref="ExpectedSetDuration"/>.
    /// </summary>
    public DateTimeOffset ExpectedEndTime => ComputedStartTime + ExpectedSetDuration;
    
    /// <summary>
    /// Time when this concert was created
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Time when this concert was last updated
    /// </summary>
    public DateTimeOffset? UpdatedAt { get; set; }
}