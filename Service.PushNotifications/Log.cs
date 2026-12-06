using dotAPNS;
using Microsoft.Extensions.Logging;

namespace Service.PushNotifications;

public static partial class Log
{
    [LoggerMessage(LogLevel.Debug, "Generated APNS payload of notification '{notificationType}'")]
    public static partial void GeneratedApnsPayload(ILogger logger, string notificationType);
    
    [LoggerMessage(LogLevel.Information, "Push notification of type {notificationType} sent")]
    public static partial void PushNotificationSent(ILogger logger, string notificationType);
    
    [LoggerMessage(LogLevel.Error, "Failed to send push notification of type {notificationType}. Reason: {reason}")]
    public static partial void FailedToSendPushNotification(ILogger logger, string notificationType, ApnsResponseReason reason);
    
    [LoggerMessage(LogLevel.Debug, "Notification of type {notificationType} sent to device with token-ID {deviceTokenId}")]
    public static partial void NotificationSentToDevice(ILogger logger, string notificationType, string deviceTokenId);
}