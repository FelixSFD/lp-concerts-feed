using Common.Jobs.Jobs;
using Database.Tours.DataObjects;
using Database.Tours.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Quartz;
using Service.PushNotifications;
using Service.PushNotifications.Notifications;

namespace Common.Jobs.Tests;

public class ConcertReminderJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task Execute_RechecksEachCandidateAndRecordsCompletedBroadcast()
    {
        var history = Substitute.For<IConcertNotificationHistoryRepository>();
        var sender = Substitute.For<IPushNotificationSender>();
        var due = Concert("due");
        var noLongerDue = Concert("changed");
        history.FindDueRemindersAsync(Now, null, Arg.Any<CancellationToken>())
            .Returns([due, noLongerDue]);
        history.FindDueRemindersAsync(Now, "due", Arg.Any<CancellationToken>()).Returns([due]);
        history.FindDueRemindersAsync(Now, "changed", Arg.Any<CancellationToken>()).Returns(Array.Empty<ConcertDo>());
        var job = new ConcertReminderJob(history, sender, new FixedTimeProvider(), NullLogger<ConcertReminderJob>.Instance);

        await job.Execute(Substitute.For<IJobExecutionContext>());

        await sender.Received(1).SendNotificationAsync(
            Arg.Is<ConcertReminderNotification>(n => n.ConcertId == "due" && n.CityName == "Berlin"), null, CancellationToken.None);
        await history.Received(1).AddAsync(Arg.Is<ConcertNotificationHistoryDo>(h =>
            h.ConcertId == "due" && h.EventType == ConcertNotificationEventType.Reminder && h.SentAt == Now), CancellationToken.None);
        await history.Received(1).FindDueRemindersAsync(Now, "changed", CancellationToken.None);
    }

    [Fact]
    public async Task Execute_SenderFailureDoesNotRecordHistoryAndContinues()
    {
        var history = Substitute.For<IConcertNotificationHistoryRepository>();
        var sender = Substitute.For<IPushNotificationSender>();
        var first = Concert("first");
        var second = Concert("second");
        history.FindDueRemindersAsync(Now, null, Arg.Any<CancellationToken>()).Returns([first, second]);
        history.FindDueRemindersAsync(Now, "first", Arg.Any<CancellationToken>()).Returns([first]);
        history.FindDueRemindersAsync(Now, "second", Arg.Any<CancellationToken>()).Returns([second]);
        sender.SendNotificationAsync(Arg.Is<ConcertReminderNotification>(n => n.ConcertId == "first"), null, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new InvalidOperationException()));
        var job = new ConcertReminderJob(history, sender, new FixedTimeProvider(), NullLogger<ConcertReminderJob>.Instance);

        await job.Execute(Substitute.For<IJobExecutionContext>());

        await history.DidNotReceive().AddAsync(Arg.Is<ConcertNotificationHistoryDo>(h => h.ConcertId == "first"), Arg.Any<CancellationToken>());
        await history.Received(1).AddAsync(Arg.Is<ConcertNotificationHistoryDo>(h => h.ConcertId == "second"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_PropagatesCancellationWithoutRecordingHistory()
    {
        var history = Substitute.For<IConcertNotificationHistoryRepository>();
        var sender = Substitute.For<IPushNotificationSender>();
        var concert = Concert("due");
        using var cts = new CancellationTokenSource();
        history.FindDueRemindersAsync(Now, null, cts.Token).Returns([concert]);
        history.FindDueRemindersAsync(Now, "due", cts.Token).Returns([concert]);
        sender.SendNotificationAsync(Arg.Any<ConcertReminderNotification>(), null, cts.Token).Returns(_ =>
        {
            cts.Cancel();
            return Task.FromCanceled(cts.Token);
        });
        var job = new ConcertReminderJob(history, sender, new FixedTimeProvider(), NullLogger<ConcertReminderJob>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await job.Execute(Substitute.For<IJobExecutionContext>(), cts.Token));
        await history.DidNotReceive().AddAsync(Arg.Any<ConcertNotificationHistoryDo>(), Arg.Any<CancellationToken>());
    }

    private static ConcertDo Concert(string id) => new()
    {
        Id = id,
        Venue = new VenueDo { CountryCode = "DEU", CurrentName = "Arena", TimeZone = "Europe/Berlin", City = new CityDo { Name = "Berlin", NativeName = "Berlin", CountryCode = "DEU" } }
    };
}

