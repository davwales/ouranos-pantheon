using Ardalis.GuardClauses;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Quartz;

namespace Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;

public static class SchedulingExtensions
{
    public const string SchedulerName = "ouranos";
    public const string TablePrefix = "scheduler.qrtz_";
    public const string DashboardPath = "/quartz";

    /// <summary>
    /// Registers the Quartz scheduler with a Postgres job store and schedules every
    /// <see cref="ScheduledJobDefinition"/> registered so far, so call it after the modules have
    /// built. Stored triggers are replaced from code on every start, so a changed cron takes
    /// effect, and jobs no longer declared are pruned. <see cref="MissedRunCatchUp"/> runs a job
    /// once at startup when its schedule came due while the gateway was down.
    /// </summary>
    public static IServiceCollection AddOuranosScheduling(
        this IServiceCollection services,
        string connectionString
    )
    {
        Guard.Against.Null(services);
        Guard.Against.NullOrWhiteSpace(connectionString);

        var definitions = services
            .Where(d => d.ServiceType == typeof(ScheduledJobDefinition))
            .Select(d => d.ImplementationInstance)
            .OfType<ScheduledJobDefinition>()
            .ToList();

        services.AddQuartz(quartz =>
        {
            quartz.ConfigureScheduler(options => options.InstanceName = SchedulerName);
            quartz.ConfigureOptions<SchedulingOptions>(options =>
            {
                options.OverwriteExistingData = true;
                options.PruneUndeclaredInGroups.Add(JobKey.DefaultGroup);
            });
            quartz.AddSchedulerListener<MissedRunCatchUp>();
            quartz.UsePersistentStore(store =>
            {
                store.UsePostgres(connectionString);
                store.ConfigureStore(options => options.TablePrefix = TablePrefix);
                store.ProvisionSchema();
                store.UseExecutionHistory();
                store.UseSystemTextJsonSerializer();
            });

            foreach (var definition in definitions)
            {
                var jobKey = new JobKey(definition.Name);

                quartz.AddJob(
                    typeof(ScheduledJobAdapter<>).MakeGenericType(definition.JobType),
                    job => job.WithIdentity(jobKey)
                );
                quartz.AddTrigger(trigger =>
                    trigger
                        .ForJob(jobKey)
                        .WithIdentity(definition.Name)
                        .WithCronSchedule(definition.CronExpression, cron =>
                            cron.InTimeZone(TimeZoneInfo.Utc)
                                .WithMisfireInstruction(CronTriggerMisfireInstruction.DoNothing)
                        )
                );
            }
        });

        services.AddQuartzDashboard();

        return services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);
    }

    /// <summary>
    /// Maps the Quartz dashboard, where jobs can be inspected and run on demand. It is served
    /// anonymously on purpose: the gateway has no authentication (ADR 0008).
    /// </summary>
    public static IEndpointRouteBuilder MapOuranosScheduling(this IEndpointRouteBuilder endpoints)
    {
        Guard.Against.Null(endpoints);

        endpoints.MapQuartzDashboard(DashboardPath).AllowAnonymous();
        return endpoints;
    }
}
