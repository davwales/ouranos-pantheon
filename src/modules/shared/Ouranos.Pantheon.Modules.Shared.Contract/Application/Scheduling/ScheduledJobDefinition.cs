namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;

/// <summary>
/// A registered job and the schedule it declared, read by the scheduler and its health check.
/// </summary>
public sealed record ScheduledJobDefinition(string Name, string CronExpression, Type JobType);
