using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Features.Health.Checks;
using Ouranos.Pantheon.Modules.Shared.Features.Health.Schemas;
using Quartz;
using Quartz.Extensibility;

namespace Ouranos.Pantheon.Modules.Shared.Tests.Features.Health.Checks;

public sealed class SchedulerHealthCheckTests
{
    private const string JobName = "SampleJob";

    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly ISchedulerFactory _schedulerFactory = Substitute.For<ISchedulerFactory>();
    private readonly IScheduler _scheduler = Substitute.For<IScheduler>();
    private readonly IExecutionHistoryStore _history = Substitute.For<IExecutionHistoryStore>();
    private readonly ITrigger _trigger = Substitute.For<ITrigger>();
    private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
    private readonly ILogger<SchedulerHealthCheck> _logger = Substitute.For<
        ILogger<SchedulerHealthCheck>
    >();

    public SchedulerHealthCheckTests()
    {
        _timeProvider.GetUtcNow().Returns(Now);
        _schedulerFactory.GetScheduler(Arg.Any<CancellationToken>()).Returns(_scheduler);
        _scheduler.SchedulerName.Returns("ouranos");
        _scheduler.GetStatus(Arg.Any<CancellationToken>()).Returns(SchedulerStatus.Running);
        _scheduler
            .GetTrigger(new TriggerKey(JobName), Arg.Any<CancellationToken>())
            .Returns(_trigger);
        _scheduler
            .GetTriggerState(new TriggerKey(JobName), Arg.Any<CancellationToken>())
            .Returns(TriggerState.Normal);
        _trigger.NextFireTimeUtc.Returns(Now.AddMinutes(1));
    }

    private SchedulerHealthCheck CreateCheck(params ScheduledJobDefinition[] definitions)
    {
        return new(_schedulerFactory, _history, definitions, _timeProvider, _logger);
    }

    private static ScheduledJobDefinition Definition()
    {
        return new(JobName, "0 * * * * ?", typeof(object));
    }

    private void SetRunStatus(JobRunResult result, string? failureMessage = null)
    {
        _history
            .GetJobRunStatus("ouranos", new JobKey(JobName), Arg.Any<CancellationToken>())
            .Returns(
                new JobRunStatus("ouranos", new JobKey(JobName), Now.AddMinutes(-1), result)
                {
                    LastFailureMessage = failureMessage,
                }
            );
    }

    [Fact]
    public async Task CheckAsync_WhenNoJobsAreRegistered_ShouldReturnNotConfigured()
    {
        // Act
        var result = await CreateCheck().CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.NotConfigured);
        result.Data.ShouldBe(new SchedulerHealthData(0, 0, 0, 0, 0));
    }

    [Fact]
    public async Task CheckAsync_WhenTheSchedulerIsNotRunning_ShouldReturnUnhealthy()
    {
        // Arrange
        _scheduler.GetStatus(Arg.Any<CancellationToken>()).Returns(SchedulerStatus.Standby);

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Data.ShouldBe(new SchedulerHealthData(0, 1, 0, 0, 1));
    }

    [Fact]
    public async Task CheckAsync_WhenTheLastRunSucceeded_ShouldReturnHealthy()
    {
        // Arrange
        SetRunStatus(JobRunResult.Succeeded);

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Healthy);
        result.Description.ShouldBe($"{JobName}: healthy");
        result.Data.ShouldBe(new SchedulerHealthData(1, 0, 0, 0, 1));
    }

    [Fact]
    public async Task CheckAsync_WhenTheLastRunFailed_ShouldReturnUnhealthyWithTheMessage()
    {
        // Arrange
        SetRunStatus(JobRunResult.Failed, "boom");

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldBe($"{JobName}: last run failed - boom");
        result.Data.ShouldBe(new SchedulerHealthData(0, 1, 0, 0, 1));
    }

    [Fact]
    public async Task CheckAsync_WhenTheJobNeverRan_ShouldReturnDegraded()
    {
        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Degraded);
        result.Description.ShouldBe($"{JobName}: never ran");
        result.Data.ShouldBe(new SchedulerHealthData(0, 0, 0, 1, 1));
    }

    [Fact]
    public async Task CheckAsync_WhenAnIdleTriggerIsPastItsFireTime_ShouldReturnDegradedOverdue()
    {
        // Arrange
        SetRunStatus(JobRunResult.Succeeded);
        _trigger.NextFireTimeUtc.Returns(Now.AddMinutes(-5));

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Degraded);
        result.Description.ShouldStartWith($"{JobName}: overdue since");
        result.Data.ShouldBe(new SchedulerHealthData(0, 0, 1, 0, 1));
    }

    [Fact]
    public async Task CheckAsync_WhenABlockedTriggerIsPastItsFireTime_ShouldNotReportOverdue()
    {
        // Arrange
        SetRunStatus(JobRunResult.Succeeded);
        _trigger.NextFireTimeUtc.Returns(Now.AddMinutes(-5));
        _scheduler
            .GetTriggerState(new TriggerKey(JobName), Arg.Any<CancellationToken>())
            .Returns(TriggerState.Blocked);

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Healthy);
    }

    [Fact]
    public async Task CheckAsync_WhenTheTriggerIsMissing_ShouldReturnUnhealthy()
    {
        // Arrange
        _scheduler
            .GetTrigger(new TriggerKey(JobName), Arg.Any<CancellationToken>())
            .Returns((ITrigger?)null);

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldBe($"{JobName}: not scheduled");
    }

    [Fact]
    public async Task CheckAsync_WhenTheTriggerIsInError_ShouldReturnUnhealthy()
    {
        // Arrange
        _scheduler
            .GetTriggerState(new TriggerKey(JobName), Arg.Any<CancellationToken>())
            .Returns(TriggerState.Error);

        // Act
        var result = await CreateCheck(Definition()).CheckAsync(CancellationToken.None);

        // Assert
        result.Status.ShouldBe(HealthStatus.Unhealthy);
        result.Description.ShouldBe($"{JobName}: trigger is in error");
    }
}
