# Common.Jobs

This project contains the configuration for jobs that are run using Quartz.NET.

The jobs from this project need to be registered during startup of the server.

## Concert reminders

`ConcertReminderJob` runs every five minutes in the clustered Quartz scheduler. It broadcasts for
non-deleted, non-cancelled concerts whose effective start (`MainStageTime`, otherwise
`PostedStartTime`) is in the next hour, excluding concerts marked as past. The job rechecks each
concert immediately before sending and skips it if **any** concert notification history entry exists.
Times in the database are UTC. The history table is created by the Tours EF migration; no DynamoDB
history is imported.

The history entry records completion of the broadcast attempt, not delivery to every device: the
push sender logs individual device failures and continues. A crash or database failure between the
broadcast and the history write can cause another broadcast on the next run. Quartz prevents
concurrent executions of this job across scheduler instances, but does not deduplicate the old Lambda.
Coordinate disabling the Lambda schedule with server rollout to avoid duplicate reminders; because old
history is not migrated, a concert recently notified by the Lambda can also be reminded again.

