using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ouranos.Pantheon.Modules.Shared.Contract;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.Postgres;
using Ouranos.Pantheon.Modules.Shared.Features.FeatureFlags;
using Ouranos.Pantheon.Modules.Shared.Features.Health;
using Ouranos.Pantheon.Modules.Shared.Infra.Postgres;
using Ouranos.Pantheon.Modules.Shared.Infra.Postgres.Notifications;
using Ouranos.Pantheon.Modules.Shared.Infra.RabbitMq;

namespace Ouranos.Pantheon.Modules.Shared;

public sealed class SharedModule : IPantheonModule
{
    public IHostApplicationBuilder Build(IHostApplicationBuilder builder)
    {
        builder
            .Services.Configure<NotificationOptions>(
                builder.Configuration.GetSection(NotificationOptions.SectionName)
            )
            .Configure<RabbitMqOptions>(
                builder.Configuration.GetSection(RabbitMqOptions.SectionName)
            )
            .AddCorePostgresModule<SharedDbContext>(
                builder.Configuration,
                typeof(SharedModule).Assembly
            )
            .AddScheduledJob<NotificationSenderJob>();

        return builder;
    }

    public async Task<IHost> Configure(IHost host)
    {
        await host.Services.ApplyCorePostgresMigrations<SharedDbContext>();
        return host;
    }

    public void MapEndpoints(WebApplication app)
    {
        FeatureFlagsEndpoint.Map(app);
        HealthEndpoint.Map(app);
    }
}
