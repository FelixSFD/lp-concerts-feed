# Concert Live Activities

Live Activities are disabled by default. They run in the existing API container and use
the same MySQL database as tours. The API applies the EF migrations on startup.

## Configuration

For deployment, configure the following variables used by `compose.deployment.yaml`:

- `APNS_LIVE_KEY_PATH`: path on the host to the Apple APNs `.p8` authentication key.
- `APNS_LIVE_KEY_ID`: APNs key identifier.
- `APNS_LIVE_TEAM_ID`: Apple developer team identifier.
- `APNS_LIVE_BUNDLE_ID`: iOS app bundle identifier, without the topic suffix.

`compose.deployment.yaml` mounts the key read-only and enables the worker. Do not commit the
key or put its content in logs. The key must be authorized for the app's Live Activity APNs
topic. Ordinary push notifications continue using the existing certificate settings.
For non-Compose hosts, configure `PushNotifications:LiveActivities:Enabled`, `KeyPath`,
`KeyId`, `TeamId` and `BundleId` using the normal `App_` configuration prefix.

The anonymous registration endpoint has a per-connection-IP rate limit. Configure trusted
forwarded headers at the reverse proxy and application boundary if per-client limiting is
required behind a proxy; arbitrary client-supplied forwarding headers must not be trusted.

## iOS integration

1. Enable the Live Activities capability in the iOS app. Start an activity locally with
   ActivityKit and request push updates. The app is responsible for its initial state.
2. Generate a random UUID and a cryptographically random 32-byte secret per activity.
   Store both securely on the device. Encode the secret as 64 hexadecimal characters.
3. Observe the activity's push-token updates. PUT the hexadecimal ActivityKit **update**
   token, the secret, and the correct `sandbox` flag to the activity registration endpoint
   in `Common.Contracts/openapi_v3.yaml`. Repeat with the same UUID and secret whenever
   the token changes. This token is not the regular APNs device token.
4. On activity dismissal, DELETE the registration with the secret in `X-Activity-Secret`.
   Never log tokens or secrets. Registrations also expire eight hours after creation.

The activity's `ContentState` must decode the following JSON keys: `concertId` (string),
`currentSongTitle` (optional string), `currentSongCount` and `expectedSongCount` (optional
non-negative integers), and `status` (`planned`, `running`, `paused`, `finished`, or
`cancelled`). The app must use the same names and optionality. `finished` and `cancelled`
are sent as ActivityKit `end` events; other phases use `update` events.

## Delivery semantics

An authorized `ManageSetlists` user can PUT the reported status through the live-status
endpoint. Use revision zero to create it, and the last observed revision to update it.
The status is independent of the scheduled concert status and can later be updated by
an automated source using the same service.

Updates and status events are saved atomically. The background worker persists delivery
progress per registration, uses a time-limited database lease across API instances, retries
failures, and may coalesce intermediate updates to the latest revision. New registrations
receive the latest available status. APNs acceptance is not a guarantee of device delivery;
messages expire at APNs after 15 minutes. Invalidated ActivityKit tokens are removed. A
token rotation during delivery causes the latest state to be sent to the replacement token.
SignalR is not implemented.

