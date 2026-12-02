using Ardalis.GuardClauses;
using Microsoft.Extensions.DependencyInjection;

namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;

public static class ScheduledJobServiceCollectionExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TJob"/> as a scoped service and schedules it under the name
    /// and cron expression it declares. Modules declare their jobs here without depending on the
    /// scheduler; the shared module turns every <see cref="ScheduledJobDefinition"/> into a
    /// scheduled job.
    /// </summary>
    public static IServiceCollection AddScheduledJob<TJob>(this IServiceCollection services)
        where TJob : class, IScheduledJob
    {
        Guard.Against.Null(services);
        Guard.Against.NullOrWhiteSpace(TJob.Name);
        Guard.Against.NullOrWhiteSpace(TJob.CronExpression);

        return services
            .AddScoped<TJob>()
            .AddSingleton(new ScheduledJobDefinition(TJob.Name, TJob.CronExpression, typeof(TJob)));
    }
}
