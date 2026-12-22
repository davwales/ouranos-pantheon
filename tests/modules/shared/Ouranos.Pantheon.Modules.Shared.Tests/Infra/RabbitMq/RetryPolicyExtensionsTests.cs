using Ardalis.GuardClauses;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Filtering;
using Ouranos.Pantheon.Modules.Shared.Infra.RabbitMq;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Shared.Tests.Infra.RabbitMq;

public sealed class RetryPolicyExtensionsTests
{
    public static TheoryData<Exception, int> Failures =>
        new()
        {
            { new NotFoundException("id", "Symbol"), 1 },
            { new ConflictException("In use."), 1 },
            { new BadRequestException("Bad input."), 1 },
            { new InvalidFilterException("Unknown field."), 1 },
            { new ArgumentException("Out of range."), 1 },
            { new InvalidOperationException("Not allowed."), 1 },
            { new FormatException("Not an id."), 1 },
            { new TimeoutException("Database timed out."), 2 },
        };

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task AddRetryPolicy_WhenAnInvokedHandlerFails_ShouldRetryOnlyTransientErrors(
        Exception failure,
        int expectedAttempts
    )
    {
        // Arrange
        var probe = new RetryProbe(failure);
        using var host = await Host.CreateDefaultBuilder()
            .ConfigureServices(services => services.AddSingleton(probe))
            .UseWolverine(options =>
            {
                options.UseRuntimeCompilation();
                options.Discovery.DisableConventionalDiscovery().IncludeType<RetryProbeHandler>();
                options.AddRetryPolicy(retryCount: 1);
            })
            .StartAsync();
        using var scope = host.Services.CreateScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        // Act
        var exception = await Record.ExceptionAsync(() => bus.InvokeAsync(new RetryProbeMessage()));

        // Assert
        exception.ShouldBeOfType(failure.GetType());
        probe.Attempts.ShouldBe(expectedAttempts);
    }

    public sealed record RetryProbeMessage;

    public sealed class RetryProbe(Exception failure)
    {
        public int Attempts { get; private set; }

        public void Fail()
        {
            Attempts++;
            throw failure;
        }
    }

    public sealed class RetryProbeHandler(RetryProbe probe)
    {
        public void Handle(RetryProbeMessage message)
        {
            probe.Fail();
        }
    }
}
