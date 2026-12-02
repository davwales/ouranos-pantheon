using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Quartz;
using Quartz.Extensibility;

namespace Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;

/// <summary>
/// When the scheduler starts, runs each job once whose schedule came due while the gateway was
/// down, judged from the last run recorded in the execution history. A job that has never run
/// waits for its schedule.
/// </summary>
public sealed class MissedRunCatchUp(
    IExecutionHistoryStore executionHistory,
    IEnumerable<ScheduledJobDefinition> definitions,
    TimeProvider timeProvider,
    ILogger<MissedRunCatchUp> logger
) : ISchedulerListener
{
    // Runs due within this window are on time; the scheduler fires them itself.
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);

    private readonly IExecutionHistoryStore _executionHistory = Guard.Against.Null(
        executionHistory
    );
    private readonly IReadOnlyList<ScheduledJobDefinition> _definitions =
    [
        .. Guard.Against.Null(definitions),
    ];
    private readonly TimeProvider _timeProvider = Guard.Against.Null(timeProvider);
    private readonly ILogger<MissedRunCatchUp> _logger = Guard.Against.Null(logger);

    public async ValueTask SchedulerStarted(
        IScheduler scheduler,
        CancellationToken cancellationToken
    )
    {
        var now = _timeProvider.GetUtcNow();

        foreach (var definition in _definitions)
        {
            var jobKey = new JobKey(definition.Name);
            var status = await _executionHistory.GetJobRunStatus(
                scheduler.SchedulerName,
                jobKey,
                cancellationToken
            );

            if (status is null)
            {
                continue;
            }

            var cron = new CronExpression(definition.CronExpression, TimeZoneInfo.Utc);
            var dueAfterLastRun = cron.GetNextValidTimeAfter(status.LastFiredAtUtc);

            if (dueAfterLastRun is null || now - dueAfterLastRun.Value <= Grace)
            {
                continue;
            }

            _logger.LogInformation(
                "Running {Job} once to catch up: it was due at {DueAt} and last ran at {LastRun}.",
                definition.Name,
                dueAfterLastRun.Value,
                status.LastFiredAtUtc
            );

            await scheduler.TriggerJob(jobKey, new JobDataMap(), cancellationToken);
        }
    }
}
