using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.StreamRun;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.StreamRun;

public sealed class StreamRunEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly Id<Conversation> _conversationId = new(Guid.NewGuid().ToString());
    private readonly ConversationRuns _runs;

    public StreamRunEndpointTests()
    {
        var services = new ServiceCollection().AddSingleton(_bus).BuildServiceProvider();
        _runs = new ConversationRuns(
            Substitute.For<ILogger<ConversationRuns>>(),
            services.GetRequiredService<IServiceScopeFactory>()
        );
    }

    private static async IAsyncEnumerable<AssistantEvent> TurnAsync(Task release)
    {
        yield return new AssistantContentEvent("Hello");
        await release;
        yield return new AssistantDoneEvent();
    }

    [Fact]
    public async Task Handle_WhenATurnIsRunning_ShouldStreamItFromTheStart()
    {
        // Arrange
        var release = new TaskCompletionSource();
        var input = new GenerateCompletionInput(
            new ConversationInput(
                new ModelInput("model", "Prompt."),
                new PersonaInput("A", "B"),
                []
            ),
            _conversationId
        );
        _bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TurnAsync(release.Task)));
        _runs.Start(_conversationId, input);

        var httpContext = new DefaultHttpContext { Response = { Body = new MemoryStream() } };

        // Act
        var streaming = StreamRunEndpoint.Handle(
            _conversationId,
            _runs,
            httpContext,
            CancellationToken.None
        );
        release.SetResult();
        var result = await streaming;

        // Assert
        result.ShouldBeOfType<EmptyHttpResult>();
        httpContext.Response.ContentType.ShouldBe("text/event-stream");
        Encoding
            .UTF8.GetString(((MemoryStream)httpContext.Response.Body).ToArray())
            .ShouldBe(
                "data: {\"$type\":\"content\",\"content\":\"Hello\"}\n\ndata: {\"$type\":\"done\"}\n\n"
            );
    }

    [Fact]
    public async Task Handle_WhenNoTurnIsRunning_ShouldReturnNotFound()
    {
        // Act
        var result = await StreamRunEndpoint.Handle(
            _conversationId,
            _runs,
            new DefaultHttpContext(),
            CancellationToken.None
        );

        // Assert
        result.ShouldBeOfType<NotFound>();
    }
}
