using Microsoft.Extensions.DependencyInjection;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;

namespace Ouranos.Pantheon.Modules.Shared.Contract.Tests.Application.Scheduling;

public sealed class ScheduledJobServiceCollectionExtensionsTests
{
    [Fact]
    public void AddScheduledJob_ShouldRegisterTheJobAsScoped()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddScheduledJob<SampleJob>();

        // Assert
        services
            .Where(d => d.ServiceType == typeof(SampleJob))
            .ShouldHaveSingleItem()
            .Lifetime.ShouldBe(ServiceLifetime.Scoped);
    }

    [Fact]
    public void AddScheduledJob_ShouldRegisterTheScheduleTheJobDeclares()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddScheduledJob<SampleJob>();

        // Assert
        using var provider = services.BuildServiceProvider();
        provider
            .GetServices<ScheduledJobDefinition>()
            .ShouldHaveSingleItem()
            .ShouldBe(new ScheduledJobDefinition("Sample", "0 0/5 * * * ?", typeof(SampleJob)));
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
