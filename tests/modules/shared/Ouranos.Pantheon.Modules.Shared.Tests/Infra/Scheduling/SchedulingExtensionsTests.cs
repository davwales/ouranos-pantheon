using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;
using Quartz;

namespace Ouranos.Pantheon.Modules.Shared.Tests.Infra.Scheduling;

public sealed class SchedulingExtensionsTests
{
    private const string ConnectionString = "Host=localhost;Database=test";

    [Fact]
    public void AddOuranosScheduling_ShouldRegisterTheSchedulerAndItsHostedService()
    {
        // Arrange
        var services = new ServiceCollection().AddScheduledJob<SampleJob>();

        // Act
        services.AddOuranosScheduling(ConnectionString);

        // Assert
        services.ShouldContain(d => d.ServiceType == typeof(ISchedulerFactory));
        services.ShouldContain(d =>
            d.ServiceType == typeof(IHostedService)
            && d.ImplementationType == typeof(QuartzHostedService)
        );
    }

    [Fact]
    public void AddOuranosScheduling_WhenTheConnectionStringIsBlank_ShouldThrow()
    {
        // Act & Assert
        Should.Throw<ArgumentException>(() => new ServiceCollection().AddOuranosScheduling(" "));
    }

    private sealed class SampleJob : IScheduledJob
    {
        public static string Name => "Sample";

        public static string CronExpression => "0 0/5 * * * ?";

        public Task Execute(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
