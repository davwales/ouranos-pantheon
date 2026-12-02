namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;

/// <summary>
/// A unit of recurring background work that declares its own name and schedule. Register it
/// with <see cref="ScheduledJobServiceCollectionExtensions.AddScheduledJob{TJob}"/>; the
/// scheduler resolves a fresh instance from a DI scope for every run.
/// </summary>
public interface IScheduledJob
{
    /// <summary>The unique name the job is stored, reported and triggered under.</summary>
    static abstract string Name { get; }

    /// <summary>
    /// The schedule in the six-field Quartz form, seconds first, with <c>?</c> for whichever of
    /// day-of-month and day-of-week is unused, evaluated in UTC (e.g. <c>0 0/5 * * * ?</c> runs
    /// every five minutes).
    /// </summary>
    static abstract string CronExpression { get; }

    Task Execute(CancellationToken cancellationToken);
}
