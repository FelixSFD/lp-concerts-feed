namespace Service.PushNotifications.Exceptions;

/// <summary>
/// Exception thrown when the application tried to use a device token that has expired.
/// This typically indicates that the user has uninstalled the app or the token is no longer valid.
/// </summary>
/// <param name="deviceToken"></param>
public class DeviceTokenExpiredException(string deviceToken, Exception? innerException = null) : PushNotificationSenderException($"The device token '{deviceToken}' has expired.", innerException)
{
    /// <summary>
    /// The token that is expired
    /// </summary>
    public string DeviceToken { get; } = deviceToken;
}