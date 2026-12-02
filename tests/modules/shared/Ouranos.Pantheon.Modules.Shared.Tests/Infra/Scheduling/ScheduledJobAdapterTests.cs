using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Infra.Scheduling;
using Quartz;

namespace Ouranos.Pantheon.Modules.Shared.Tests.Infra.Scheduling;

public sealed class ScheduledJobAdapterTests
{
    [Fact]
    public async Task Execute_ShouldRunTheJobWithTheCancellationToken()
    {
        // Arrange
        var job = new RecordingJob();
        var adapter = new ScheduledJobAdapter<RecordingJob>(job);
        using var cts = new CancellationTokenSource();

        // Act
        await adapter.Execute(Substitute.For<IJobExecutionContext>(), cts.Token);

        // Assert
        job.ReceivedToken.ShouldBe(cts.Token);
    }

    [Fact]
    public async Task Execute_WhenTheJobThrows_ShouldPropagateTheException()
    {
        // Arrange
        var adapter = new ScheduledJobAdapter<FailingJob>(new FailingJob());

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await adapter.Execute(Substitute.For<IJobExecutionContext>(), CancellationToken.None)
        );
    }

    private sealed class RecordingJob : IScheduledJob
    {
        public static string Name => nameof(RecordingJob);

        public static string CronExpression => "0 * * * * ?";

        public CancellationToken? ReceivedToken { get; private set; }

        public Task Execute(CancellationToken cancellationToken)
        {
            ReceivedToken = cancellationToken;
            return Task.CompletedTask;
        }
    }

    private sealed class FailingJob : IScheduledJob
    {
        public static string Name => nameof(FailingJob);

        public static string CronExpression => "0 * * * * ?";

        public Task Execute(CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("boom");
        }
    }
}
