using Microsoft.AspNetCore.Http.HttpResults;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.GenerateConversationName;

public sealed class GenerateConversationNameEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnOkWithTheName()
    {
        // Arrange
        var ct = CancellationToken.None;
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var expected = new GenerateConversationNameResponse(conversationId, "Trip planning", true);

        _bus.InvokeAsync<GenerateConversationNameResponse>(
                Arg.Any<object>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(expected));

        // Act
        var result = await GenerateConversationNameEndpoint.Handle(conversationId, _bus, ct);

        // Assert
        result.ShouldBeOfType<Ok<GenerateConversationNameResponse>>().Value.ShouldBe(expected);
        await _bus.Received(1)
            .InvokeAsync<GenerateConversationNameResponse>(
                Arg.Is<GenerateConversationNameInput>(i => i.ConversationId == conversationId),
                ct
            );
    }
}
