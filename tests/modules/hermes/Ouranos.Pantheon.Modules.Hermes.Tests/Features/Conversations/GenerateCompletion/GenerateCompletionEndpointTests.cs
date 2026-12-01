using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.GenerateCompletion;

public sealed class GenerateCompletionEndpointTests
{
    private const string Reply =
        "data: {\"$type\":\"content\",\"content\":\"Hello\"}\n\ndata: {\"$type\":\"done\"}\n\n";

    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly ConversationRuns _runs;
    private readonly DefaultHttpContext _httpContext = new()
    {
        Response = { Body = new MemoryStream() },
    };

    public GenerateCompletionEndpointTests()
    {
        var services = new ServiceCollection().AddSingleton(_bus).BuildServiceProvider();
        _runs = new ConversationRuns(
            Substitute.For<ILogger<ConversationRuns>>(),
            services.GetRequiredService<IServiceScopeFactory>()
        );
    }

    private GenerateCompletionInput SetupTurn(Id<Conversation>? conversationId)
    {
        var input = new GenerateCompletionInput(
            new ConversationInput(
                new ModelInput("model", "Prompt."),
                new PersonaInput("A", "B"),
                []
            ),
            conversationId
        );
        _bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TurnAsync()));
        return input;
    }

    private static async IAsyncEnumerable<AssistantEvent> TurnAsync()
    {
        await Task.Yield();
        yield return new AssistantContentEvent("Hello");
        yield return new AssistantDoneEvent();
    }

    private string Written()
    {
        return Encoding.UTF8.GetString(((MemoryStream)_httpContext.Response.Body).ToArray());
    }

    [Fact]
    public async Task Handle_WhenTheChatIsUnsaved_ShouldStreamTheTurnWithTheRequest()
    {
        // Arrange
        using var request = new CancellationTokenSource();
        var input = SetupTurn(conversationId: null);

        // Act
        await GenerateCompletionEndpoint.Handle(input, _bus, _runs, _httpContext, request.Token);

        // Assert
        Written().ShouldBe(Reply);
        await _bus.Received(1).InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, request.Token);
    }

    [Fact]
    public async Task Handle_WhenTheConversationIsSaved_ShouldStreamARunThatDoesNotEndWithTheRequest()
    {
        // Arrange
        using var request = new CancellationTokenSource();
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var input = SetupTurn(conversationId);

        // Act
        await GenerateCompletionEndpoint.Handle(input, _bus, _runs, _httpContext, request.Token);

        // Assert
        Written().ShouldBe(Reply);
        await _bus.DidNotReceive()
            .InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, request.Token);
    }
}
