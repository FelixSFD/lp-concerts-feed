using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Common.Database.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Database.Users.DataObjects;

/// <summary>Bookmark states for which a device receives a notification.</summary>
[Flags]
public enum NotificationBookmarkStatuses
{
    /// <summary>No bookmark states are selected.</summary>
    Empty = 0,
    
    /// <summary>Concerts without a bookmark.</summary>
    None = 1,
    
    /// <summary>Bookmarked concerts.</summary>
    Bookmarked = 2,
    
    /// <summary>Concerts the user is attending.</summary>
    Attending = 4,
    
    /// <summary>All supported bookmark states.</summary>
    All = None | Bookmarked | Attending
}

/// <summary>A device's push token, optional owner, and notification preferences.</summary>
[Table("DeviceToken")]
[Index(nameof(Platform), nameof(Token), IsUnique = true)]
public class DeviceTokenDo : BaseDo, ITimestampedDataObject
{
    /// <summary>Maximum number of characters accepted in a device token.</summary>
    public const int DeviceTokenMaxLength = 512;
    
    /// <summary>The platform used for APNs registrations.</summary>
    public const string PlatformApple = "Apple";

    /// <summary>Stable identifier of the registration.</summary>
    [Key, MaxLength(36)]
    public string Id { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>The device token issued by the push provider.</summary>
    [MaxLength(DeviceTokenMaxLength)]
    public required string Token { get; set; }
    
    /// <summary>The platform that issued the token.</summary>
    [MaxLength(16)]
    public required string Platform { get; set; }
    
    /// <summary>The associated user, or null for an anonymous device.</summary>
    [MaxLength(DataConstants.UserIdLength)]
    public string? UserId { get; set; }
    
    /// <summary>Whether to send concert reminders.</summary>
    public bool ReceiveConcertReminders { get; set; } = true;
    
    /// <summary>Bookmark states eligible for concert reminders.</summary>
    public NotificationBookmarkStatuses ConcertRemindersStatus { get; set; } = NotificationBookmarkStatuses.All;
    
    /// <summary>Whether to send main-stage time updates.</summary>
    public bool ReceiveMainStageTimeUpdates { get; set; } = true;
    
    /// <summary>Bookmark states eligible for main-stage time updates.</summary>
    public NotificationBookmarkStatuses MainStageTimeUpdatesStatus { get; set; } = NotificationBookmarkStatuses.All;
    
    /// <summary>Whether to send setlist song premiere alerts.</summary>
    public bool ReceiveSetlistSongPremiereAlerts { get; set; } = true;
    
    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }
    
    /// <inheritdoc />
    public DateTimeOffset? UpdatedAt { get; set; }
    
    /// <summary>When a notification was last sent using this token.</summary>
    public DateTimeOffset? LastUsedAt { get; set; }
    
    /// <summary>
    /// When the device token expires and can no longer be used. This is usually set when the server rejected a notification due to an expired token, and the device should re-register for push notifications.
    /// If null or in the future, the token is considered valid until the server indicates otherwise.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; set; }
}
