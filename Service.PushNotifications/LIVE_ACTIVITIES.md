# Concert Live Activities

Live Activities are disabled by default. When enabled, the durable broadcast worker runs in
the API container and uses the tours MySQL database. The API applies the EF migrations on startup.

## Configuration

Configure the following deployment variables in `compose.deployment.yaml`:

- `APNS_LIVE_KEY_ID`: APNs authentication-key identifier.
- `APNS_LIVE_TEAM_ID`: Apple developer team identifier.
- `APNS_LIVE_BUNDLE_ID`: iOS app bundle identifier, without the topic suffix.
- `APNS_LIVE_SANDBOX`: `true` for APNs sandbox, `false` for production (default).

The `.p8` key is mounted read-only at `/certs/apns_live_auth.p8`. Never commit it or log its
contents. For non-Compose hosts, configure `PushNotifications:LiveActivities:Enabled`,
`KeyPath`, `KeyId`, `TeamId`, `BundleId`, and `Sandbox` with the normal `App_` prefix.
Ordinary push notifications continue using the existing certificate and device-token storage.

## iOS integration

Start the Live Activity locally with ActivityKit and use the broadcast-channel start/update
flow supported by the app. On `Planned` → `LiveRightNow`, the server creates a channel and
sends a silent push containing `concertId` and `broadcastChannelId` to ordinary registered
APNs device tokens. The app can then subscribe its activity to that channel. The channel ID
is also included in the live-status response when available.

The ActivityKit content state contains `concertId`, `currentSongTitle`, `currentSongCount`,
`expectedSongCount`, and `status` (`planned`, `running`, `paused`, `finished`, or `cancelled`).
`finished` and `cancelled` are sent as `end` events; other phases use `update` events.

### Push-to-start tokens

The app registers the ActivityKit push-to-start token with
`PUT /v3/notifications/push/live-activity/start-token` and the body
`{ "deviceToken": "…", "userId": "…" }`. `userId` is optional; if supplied, it must match the
authenticated user. Register again whenever iOS issues a new token. Tokens are only stored for
now; the server does not yet start Live Activities remotely.

## Delivery semantics

Live-status snapshots and revisions are persisted before publication. The worker claims
database rows with expiring leases, creates and persists channels, announces channel IDs,
and sends the newest pending revision (intermediate revisions may be coalesced). Failed work
uses bounded exponential backoff and is retried after restart. A terminal status is sent before
the channel is deleted. All-device announcements are retried if any eligible APNs token send
fails; therefore some devices may receive duplicates. APNs acceptance is not proof that a
device received or processed a push. SignalR is not implemented.

