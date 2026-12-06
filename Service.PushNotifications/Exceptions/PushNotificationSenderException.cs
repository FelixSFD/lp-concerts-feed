namespace Service.PushNotifications.Exceptions;

/// <summary>
/// Represents an exception that occurs when sending a push notification fails.
/// </summary>
public class PushNotificationSenderException(string message, Exception? innerException = null) : Exception(message, innerException)
{
    public PushNotificationSenderException() : this("Failed to send push notification.")
    {
    }
    
    public PushNotificationSenderException(Exception innerException) : this("Failed to send push notification.", innerException)
    {
    }
}