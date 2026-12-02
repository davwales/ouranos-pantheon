using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Features.Health.Schemas;
using Quartz;
using Quartz.Extensibility;

namespace Ouranos.Pantheon.Modules.Shared.Features.Health.Checks;

/// <summary>
/// Reports each scheduled job from its trigger and the execution history Quartz keeps in the
/// database: failed when the last run threw or the trigger is broken, overdue when an idle
/// trigger is past its fire time, and never-ran until the first run is recorded.
/// </summary>
public sealed class SchedulerHealthCheck(
    ISchedulerFactory schedulerFactory,
    IExecutionHistoryStore executionHistory,
    IEnumerable<ScheduledJobDefinition> definitions,
    TimeProvider timeProvider,
    ILogger<SchedulerHealthCheck> logger
) : IHealthCheck
{
    private static readonly TimeSpan OverdueGrace = TimeSpan.FromMinutes(2);

    private readonly ISchedulerFactory _schedulerFactory = Guard.Against.Null(schedulerFactory);
    private readonly IExecutionHistoryStore _executionHistory = Guard.Against.Null(
        executionHistory
    );
    private readonly IReadOnlyList<ScheduledJobDefinition> _definitions =
    [
        .. Guard.Against.Null(definitions),
    ];
    private readonly TimeProvider _timeProvider = Guard.Against.Null(timeProvider);
    private readonly ILogger<SchedulerHealthCheck> _logger = Guard.Against.Null(logger);

    public string Name => "scheduler";

    public async Task<HealthCheckResult> CheckAsync(CancellationToken cancellationToken)
    {
        _logger.LogTrace("Checking scheduler health.");

        var now = _timeProvider.GetUtcNow();

        if (_definitions.Count == 0)
        {
            return new HealthCheckResult(
                HealthStatus.NotConfigured,
                "No scheduled jobs registered",
                now.UtcDateTime,
                new SchedulerHealthData(0, 0, 0, 0, 0)
            );
        }

        var scheduler = await _schedulerFactory.GetScheduler(cancellationToken);

        if (await scheduler.GetStatus(cancellationToken) != SchedulerStatus.Running)
        {
            return new HealthCheckResult(
                HealthStatus.Unhealthy,
                "Scheduler is not running",
                now.UtcDateTime,
                new SchedulerHealthData(0, _definitions.Count, 0, 0, _definitions.Count)
            );
        }

        var overallStatus = HealthStatus.Healthy;
        var details = new List<string>();
        int healthy = 0,
            failed = 0,
            overdue = 0,
            neverRan = 0;

        foreach (var definition in _definitions.OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            var (status, detail) = await CheckJobAsync(
                scheduler,
                definition.Name,
                now,
                cancellationToken
            );

            details.Add($"{definition.Name}: {detail}");
            overallStatus = WorstOf(overallStatus, ToHealthStatus(status));

            switch (status)
            {
                case JobHealth.Failed:
                    failed++;
                    break;
                case JobHealth.Overdue:
                    overdue++;
                    break;
                case JobHealth.NeverRan:
                    neverRan++;
                    break;
                default:
                    healthy++;
                    break;
            }
        }

        var description = string.Join("; ", details);
        var data = new SchedulerHealthData(healthy, failed, overdue, neverRan, _definitions.Count);

        _logger.LogDebug(
            "Scheduler health check result: {Status} - {Description}.",
            overallStatus,
            description
        );

        return new HealthCheckResult(overallStatus, description, now.UtcDateTime, data);
    }

    private async Task<(JobHealth Status, string Detail)> CheckJobAsync(
        IScheduler scheduler,
        string name,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var triggerKey = new TriggerKey(name);
        var trigger = await scheduler.GetTrigger(triggerKey, cancellationToken);

        if (trigger is null)
        {
            return (JobHealth.Failed, "not scheduled");
        }

        var triggerState = await scheduler.GetTriggerState(triggerKey, cancellationToken);

        if (triggerState == TriggerState.Error)
        {
            return (JobHealth.Failed, "trigger is in error");
        }

        var runStatus = await _executionHistory.GetJobRunStatus(
            scheduler.SchedulerName,
            new JobKey(name),
            cancellationToken
        );

        if (runStatus?.LastResult == JobRunResult.Failed)
        {
            return (JobHealth.Failed, $"last run failed - {runStatus.LastFailureMessage}");
        }

        // A blocked trigger is one whose job is still running, which is not overdue.
        var nextFire = trigger.NextFireTimeUtc;
        if (
            triggerState == TriggerState.Normal
            && nextFire is not null
            && now - nextFire.Value > OverdueGrace
        )
        {
            return (JobHealth.Overdue, $"overdue since {nextFire.Value:O}");
        }

        return runStatus is null
            ? (JobHealth.NeverRan, "never ran")
            : (JobHealth.Healthy, "healthy");
    }

    private static HealthStatus WorstOf(HealthStatus current, HealthStatus candidate)
    {
        if (candidate == HealthStatus.Unhealthy || current == HealthStatus.Unhealthy)
        {
            return HealthStatus.Unhealthy;
        }

        return candidate == HealthStatus.Degraded ? HealthStatus.Degraded : current;
    }

    private static HealthStatus ToHealthStatus(JobHealth health)
    {
        return health switch
        {
            JobHealth.Failed => HealthStatus.Unhealthy,
            JobHealth.Overdue or JobHealth.NeverRan => HealthStatus.Degraded,
            _ => HealthStatus.Healthy,
        };
    }

    private enum JobHealth
    {
        Healthy,
        Failed,
        Overdue,
        NeverRan,
    }
}
