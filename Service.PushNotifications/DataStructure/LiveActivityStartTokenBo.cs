namespace Service.PushNotifications.DataStructure;

/// <summary>A Live Activity push-to-start token reported by a device.</summary>
public class LiveActivityStartTokenBo
{
    /// <summary>The push-to-start token issued by Apple.</summary>
    public required string Token { get; init; }

    /// <summary>The associated user, or null for an anonymous device.</summary>
    public string? UserId { get; init; }
}
