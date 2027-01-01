using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Tours.DataObjects;

/// <summary>An anonymous ActivityKit registration and its delivery state.</summary>
[Table("ConcertLiveActivityRegistration")]
[Index(nameof(Sandbox), nameof(Token), IsUnique = true)]
[Index(nameof(ConcertId), nameof(ExpiresAt))]
[Index(nameof(ExpiresAt))]
public sealed class ConcertLiveActivityRegistrationDo
{
    /// <summary>Random client-generated registration identifier.</summary>
    [Key, MaxLength(36)]
    public required string Id { get; set; }

    /// <summary>Concert associated with this activity.</summary>
    [MaxLength(DataConstants.ConcertIdLength)]
    public required string ConcertId { get; set; }

    /// <summary>ActivityKit update token, distinct from a normal device token.</summary>
    [MaxLength(512)]
    public required string Token { get; set; }

    /// <summary>Whether the token belongs to the APNs sandbox.</summary>
    public bool Sandbox { get; set; }

    /// <summary>Hash of a random client-held secret used to authorize rotation and removal.</summary>
    [MaxLength(32)]
    public required byte[] SecretHash { get; set; }

    /// <summary>Time at which the registration was created.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Time after which no more updates may be sent.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Revision last acknowledged by APNs for the current token.</summary>
    public long LastDeliveredRevision { get; set; }

    /// <summary>Timestamp of the last attempted APNs payload, in Unix seconds.</summary>
    public long? LastAttemptTimestamp { get; set; }

    /// <summary>Earliest time at which delivery may be attempted again.</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>Number of consecutive transient delivery failures.</summary>
    public int FailedAttempts { get; set; }

    /// <summary>Random identifier of the worker holding the delivery lease.</summary>
    [MaxLength(36)]
    public string? LeaseOwner { get; set; }

    /// <summary>Time at which a delivery lease expires.</summary>
    public DateTimeOffset? LeaseExpiresAt { get; set; }

    /// <summary>Monotonically increasing version of the registration and its token.</summary>
    [ConcurrencyCheck]
    public long Version { get; set; }
}


