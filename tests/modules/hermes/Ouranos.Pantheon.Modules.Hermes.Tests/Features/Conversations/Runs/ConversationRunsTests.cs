using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.Runs;

public sealed class ConversationRunsTests
{
    private static readonly AssistantEvent Hello = new AssistantContentEvent("Hello");

    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly Id<Conversation> _conversationId = new(Guid.NewGuid().ToString());
    private readonly GenerateCompletionInput _input;
    private readonly ConversationRuns _runs;

    // Lets a test hold the turn open until it has looked at the running state.
    private readonly TaskCompletionSource _release = new();

    public ConversationRunsTests()
    {
        _input = new GenerateCompletionInput(
            new ConversationInput(
                new ModelInput("model", "Prompt."),
                new PersonaInput("A", "B"),
                []
            ),
            _conversationId
        );

        var services = new ServiceCollection().AddSingleton(_bus).BuildServiceProvider();
        _runs = new ConversationRuns(
            Substitute.For<ILogger<ConversationRuns>>(),
            services.GetRequiredService<IServiceScopeFactory>()
        );
    }

    private void SetupTurn(Exception? failWith = null)
    {
        _bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(_input, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(TurnAsync(failWith, call.Arg<CancellationToken>())));
    }

    private async IAsyncEnumerable<AssistantEvent> TurnAsync(
        Exception? failWith,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        yield return Hello;
        await _release.Task.WaitAsync(cancellationToken);

        if (failWith is not null)
        {
            throw failWith;
        }

        yield return new AssistantDoneEvent();
    }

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
    public async Task Start_WhenTheTurnFinishes_ShouldBufferItsEventsAndForgetTheRun()
    {
        // Arrange
        SetupTurn();

        // Act
        var run = _runs.Start(_conversationId, _input);
        var found = _runs.Find(_conversationId);
        _release.SetResult();
        var events = await CollectAsync(run.ReadAsync());

        // Assert
        found.ShouldBeSameAs(run);
        events.ShouldBe([Hello, new AssistantDoneEvent()]);
        _runs.Find(_conversationId).ShouldBeNull();
    }

    [Fact]
    public async Task Start_WhenTheConversationIsAlreadyRunning_ShouldThrowConflictException()
    {
        // Arrange
        SetupTurn();
        var run = _runs.Start(_conversationId, _input);

        // Act & Assert
        Should.Throw<ConflictException>(() => _runs.Start(_conversationId, _input));

        _release.SetResult();
        await CollectAsync(run.ReadAsync());
    }

    [Fact]
    public async Task Start_WhenTheRunIsStopped_ShouldEndItWithoutAnError()
    {
        // Arrange
        SetupTurn();
        var run = _runs.Start(_conversationId, _input);

        // Act
        run.Stop();
        var events = await CollectAsync(run.ReadAsync());

        // Assert
        events.ShouldBe([Hello]);
        _runs.Find(_conversationId).ShouldBeNull();
    }

    [Fact]
    public async Task Start_WhenTheTurnFails_ShouldEndTheRunWithAnErrorEvent()
    {
        // Arrange
        SetupTurn(new InvalidOperationException("boom"));
        var run = _runs.Start(_conversationId, _input);

        // Act
        _release.SetResult();
        var events = await CollectAsync(run.ReadAsync());

        // Assert
        events.ShouldBe([Hello, new AssistantErrorEvent(ConversationRuns.RunFailedMessage)]);
        _runs.Find(_conversationId).ShouldBeNull();
    }

    [Fact]
    public void Find_WhenNothingIsRunning_ShouldReturnNull()
    {
        // Act & Assert
        _runs.Find(_conversationId).ShouldBeNull();
    }
}
