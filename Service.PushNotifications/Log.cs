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
    
    [LoggerMessage(LogLevel.Trace, "'{filterType}' is checking if we can send this notification to device with token-ID '{deviceTokenId}'")]
    public static partial void ApplyDeviceTokenFilterStart(ILogger logger, string filterType, string deviceTokenId);
    
    [LoggerMessage(LogLevel.Debug, "'{filterType}' result for token ID '{deviceTokenId}': {result}")]
    public static partial void ApplyDeviceTokenFilterResult(ILogger logger, string filterType, string deviceTokenId, bool result);

    [LoggerMessage(11000, LogLevel.Warning, "Push notification queue is full; notification of type {notificationType} was dropped")]
    public static partial void PushNotificationQueueFull(ILogger logger, string notificationType);

    [LoggerMessage(11001, LogLevel.Error, "Failed to send queued push notification of type {notificationType}")]
    public static partial void BackgroundPushNotificationFailed(ILogger logger, string notificationType, Exception exception);
    
    [LoggerMessage(11002, LogLevel.Information, "Stopping processing of queued push notifications...")]
    public static partial void StoppingNotificationQueueProcessing(ILogger logger);
    
    [LoggerMessage(11003, LogLevel.Debug, "Starting processing of queued push notification of type {notificationType}")]
    public static partial void ProcessingQueuedNotificationOfTypeStart(ILogger logger, string notificationType);
    
    [LoggerMessage(11004, LogLevel.Debug, "Finished processing of queued push notification of type {notificationType}")]
    public static partial void ProcessingQueuedNotificationOfTypeSuccess(ILogger logger, string notificationType);
    
    [LoggerMessage(11005, LogLevel.Debug, "Failed to send notification of type {notificationType} to device with token-ID {deviceTokenId}")]
    public static partial void FailedToSendNotificationToDevice(ILogger logger, string notificationType, string deviceTokenId, Exception exception);
    
    [LoggerMessage(11006, LogLevel.Warning, "Failed to send notification of type {notificationType} to device with token-ID {deviceTokenId} because the token is expired.")]
    public static partial void FailedToSendNotificationToDeviceExpiredToken(ILogger logger, string notificationType, string deviceTokenId, Exception exception);
    
    [LoggerMessage(11007, LogLevel.Information, "Device token with ID '{deviceTokenId}' is expired and should be deleted.")]
    public static partial void DeviceTokenExpired(ILogger logger, string deviceTokenId);
    
    [LoggerMessage(11008, LogLevel.Error, "Failed to mark device token with ID '{deviceTokenId}' as expired.")]
    public static partial void FailedToMarkDeviceTokenAsExpired(ILogger logger, string deviceTokenId, Exception exception);
    
    [LoggerMessage(11009, LogLevel.Error, "Failed to save updated token metadata.")]
    public static partial void FailedToSaveUpdatedTokenMetadata(ILogger logger, Exception exception);

    [LoggerMessage(11010, LogLevel.Warning, "Live Activity APNs request failed: {reason}")]
    public static partial void LiveActivityDeliveryFailed(ILogger logger, string reason);

    [LoggerMessage(11011, LogLevel.Error, "Live Activity background processing failed: {exceptionType}")]
    public static partial void LiveActivityWorkerFailed(ILogger logger, string exceptionType);
}