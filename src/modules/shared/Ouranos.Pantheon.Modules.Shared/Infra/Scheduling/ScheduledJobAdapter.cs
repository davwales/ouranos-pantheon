using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Quartz;

namespace Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;

/// <summary>
/// Runs an <see cref="IScheduledJob"/> as a Quartz job, so modules never reference Quartz.
/// Quartz resolves the adapter (and through it the job) from a fresh DI scope per run.
/// </summary>
[DisallowConcurrentExecution]
public sealed class ScheduledJobAdapter<TJob>(TJob job) : IJob
    where TJob : IScheduledJob
{
    private readonly TJob _job = Guard.Against.Null(job);

    public async ValueTask Execute(
        IJobExecutionContext context,
        CancellationToken cancellationToken
    )
    {
        await _job.Execute(cancellationToken);
    }
}
