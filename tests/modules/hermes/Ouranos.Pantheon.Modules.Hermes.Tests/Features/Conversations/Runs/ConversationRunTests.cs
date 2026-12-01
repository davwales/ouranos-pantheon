using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.Runs;

public sealed class ConversationRunTests
{
    private static readonly AssistantEvent Hello = new AssistantContentEvent("Hello");
    private static readonly AssistantEvent World = new AssistantContentEvent(" world");

    private static async Task<List<AssistantEvent>> CollectAsync(
        IAsyncEnumerable<AssistantEvent> events
    )
    {
        var collected = new List<AssistantEvent>();
        await foreach (var assistantEvent in events)
        {
            collected.Add(assistantEvent);
        }

        return collected;
    }

    [Fact]
    public async Task ReadAsync_WhenTheRunHasEnded_ShouldReplayEveryEvent()
    {
        // Arrange
        var run = new ConversationRun();
        run.Append(Hello);
        run.Append(World);
        run.Complete();

        // Act
        var events = await CollectAsync(run.ReadAsync());

        // Assert
        events.ShouldBe([Hello, World]);
    }

    [Fact]
    public async Task ReadAsync_WhenJoinedMidRun_ShouldReplayThenFollowUntilTheRunEnds()
    {
        // Arrange
        var run = new ConversationRun();
        run.Append(Hello);
        await using var reader = run.ReadAsync().GetAsyncEnumerator();

        // Act
        (await reader.MoveNextAsync()).ShouldBeTrue();
        var replayed = reader.Current;
        var next = reader.MoveNextAsync();
        var wasWaiting = !next.IsCompleted;
        run.Append(World);
        (await next).ShouldBeTrue();
        var followed = reader.Current;
        run.Complete();

        // Assert
        replayed.ShouldBe(Hello);
        wasWaiting.ShouldBeTrue();
        followed.ShouldBe(World);
        (await reader.MoveNextAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task ReadAsync_WhenSeveralReadersFollow_ShouldGiveEachEveryEvent()
    {
        // Arrange
        var run = new ConversationRun();
        var first = CollectAsync(run.ReadAsync());
        run.Append(Hello);
        var second = CollectAsync(run.ReadAsync());

        // Act
        run.Append(World);
        run.Complete();

        // Assert
        (await first).ShouldBe([Hello, World]);
        (await second).ShouldBe([Hello, World]);
    }

    [Fact]
    public async Task ReadAsync_WhenTheReaderLeaves_ShouldStopReadingWithoutStoppingTheRun()
    {
        // Arrange
        var run = new ConversationRun();
        using var leave = new CancellationTokenSource();
        var reading = CollectAsync(run.ReadAsync(leave.Token));

        // Act
        await leave.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(() => reading);
        run.Stopping.IsCancellationRequested.ShouldBeFalse();
    }

    [Fact]
    public void Stop_ShouldCancelTheTurn()
    {
        // Arrange
        var run = new ConversationRun();

        // Act
        run.Stop();

        // Assert
        run.Stopping.IsCancellationRequested.ShouldBeTrue();
    }
}
