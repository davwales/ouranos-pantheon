using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;
using Quartz;
using Quartz.Extensibility;

namespace Ouranos.Pantheon.Modules.Shared.Tests.Infra.Scheduling;

public sealed class MissedRunCatchUpTests
{
    private const string SchedulerName = "ouranos";
    private const string JobName = "EveryFiveMinutes";

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 30, TimeSpan.Zero);

    private readonly IExecutionHistoryStore _history = Substitute.For<IExecutionHistoryStore>();
    private readonly IScheduler _scheduler = Substitute.For<IScheduler>();
    private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();

    public MissedRunCatchUpTests()
    {
        _timeProvider.GetUtcNow().Returns(Now);
        _scheduler.SchedulerName.Returns(SchedulerName);
    }

    private MissedRunCatchUp CreateCatchUp()
    {
        return new(
            _history,
            [new ScheduledJobDefinition(JobName, "0 0/5 * * * ?", typeof(object))],
            _timeProvider,
            Substitute.For<ILogger<MissedRunCatchUp>>()
        );
    }

    private void SetLastRun(DateTimeOffset lastFiredAt)
    {
        _history
            .GetJobRunStatus(SchedulerName, new JobKey(JobName), Arg.Any<CancellationToken>())
            .Returns(
                new JobRunStatus(
                    SchedulerName,
                    new JobKey(JobName),
                    lastFiredAt,
                    JobRunResult.Succeeded
                )
            );
    }

    [Fact]
    public async Task SchedulerStarted_WhenARunWasMissed_ShouldTriggerTheJobOnce()
    {
        // Arrange: the 11:50 and 11:55 runs were missed.
        SetLastRun(Now.AddMinutes(-15));

        // Act
        await CreateCatchUp().SchedulerStarted(_scheduler, CancellationToken.None);

        // Assert
        await _scheduler
            .Received(1)
            .TriggerJob(new JobKey(JobName), Arg.Any<JobDataMap>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SchedulerStarted_WhenTheNextRunIsDueOnlyNow_ShouldLeaveItToTheScheduler()
    {
        // Arrange: last ran 11:55; the 12:00 run is within the grace window.
        SetLastRun(new DateTimeOffset(2026, 12, 2, 11, 55, 0, TimeSpan.Zero));

        // Act
        await CreateCatchUp().SchedulerStarted(_scheduler, CancellationToken.None);

        // Assert
        await _scheduler.DidNotReceiveWithAnyArgs().TriggerJob(default!, default!, default);
    }

    [Fact]
    public async Task SchedulerStarted_WhenTheJobNeverRan_ShouldWaitForItsSchedule()
    {
        // Act
        await CreateCatchUp().SchedulerStarted(_scheduler, CancellationToken.None);

        // Assert
        await _scheduler.DidNotReceiveWithAnyArgs().TriggerJob(default!, default!, default);
    }
}
