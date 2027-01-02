using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;

namespace Database.Users.DataObjects;

/// <summary>A token that allows starting a Live Activity on an iOS device remotely.</summary>
[Table("LiveActivityStartToken")]
public class LiveActivityStartTokenDo : BaseDo, ITimestampedDataObject
{
    /// <summary>The push-to-start token issued by Apple.</summary>
    [Key, MaxLength(DeviceTokenDo.DeviceTokenMaxLength)]
    public required string Token { get; set; }

    /// <summary>The associated user, or null for an anonymous device.</summary>
    [MaxLength(DataConstants.UserIdLength)]
    public string? UserId { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>When the token expired. Null while it is considered valid.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }
}
