# Service.PushNotifications

This service provides a push notification sender that can send notifications to Apple devices via the Apple Push Notification service (APNs). It supports sending notifications to specific users or broadcasting to all registered devices.

The service is also responsible for managing the device tokens.

## Push notification recipients

To add a notification type, implement its APNs payload in a `BasePushNotification`
subclass, add a `PushNotificationRecipientFilter<TNotification>` for its registered
users' device preferences. Register exactly
one filter per notification type, even if all registered users are eligible. Missing
or duplicate filters cause the send to fail before any device is contacted.
Any class implementing `IPushNotificationRecipientFilter` is automatically registered with the
dependency injection container.

The sender bypasses these filters for anonymous devices during broadcasts: those
devices receive all notifications and filter locally. A send addressed to a user
only considers devices associated with that exact user ID. Filters should pass the
provided cancellation token to any repository queries.
