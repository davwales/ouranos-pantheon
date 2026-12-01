using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.StopRun;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.StopRun;

public sealed class StopRunEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly Id<Conversation> _conversationId = new(Guid.NewGuid().ToString());
    private readonly ConversationRuns _runs;

    public StopRunEndpointTests()
    {
        var services = new ServiceCollection().AddSingleton(_bus).BuildServiceProvider();
        _runs = new ConversationRuns(
            Substitute.For<ILogger<ConversationRuns>>(),
            services.GetRequiredService<IServiceScopeFactory>()
        );
    }

    private static async IAsyncEnumerable<AssistantEvent> NeverEndingTurnAsync(
        CancellationToken cancellationToken
    )
    {
        yield return new AssistantContentEvent("Hello");
        await Task.Delay(Timeout.Infinite, cancellationToken);
    }

    [Fact]
    public async Task Handle_WhenATurnIsRunning_ShouldStopIt()
    {
        // Arrange
        var input = new GenerateCompletionInput(
            new ConversationInput(
                new ModelInput("model", "Prompt."),
                new PersonaInput("A", "B"),
                []
            ),
            _conversationId
        );
        _bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(NeverEndingTurnAsync(call.Arg<CancellationToken>())));
        var run = _runs.Start(_conversationId, input);

        // Act
        var result = StopRunEndpoint.Handle(_conversationId, _runs);

        // Assert
        result.ShouldBeOfType<NoContent>();
        await foreach (var _ in run.ReadAsync()) { }
        _runs.Find(_conversationId).ShouldBeNull();
    }

    [Fact]
    public void Handle_WhenNoTurnIsRunning_ShouldStillSucceed()
    {
        // Act
        var result = StopRunEndpoint.Handle(_conversationId, _runs);

        // Assert
        result.ShouldBeOfType<NoContent>();
    }
}
