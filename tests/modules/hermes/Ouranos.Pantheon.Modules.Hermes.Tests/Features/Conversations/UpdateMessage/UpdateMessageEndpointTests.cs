using Microsoft.AspNetCore.Http.HttpResults;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.UpdateMessage;

public sealed class UpdateMessageEndpointTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Handle_WhenCalled_ShouldReturnOk()
    {
        // Arrange
        var ct = CancellationToken.None;
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var messageId = new Id<Message>(Guid.NewGuid().ToString());
        var input = new UpdateMessageInput(conversationId, messageId, "Corrected");
        _bus.InvokeAsync<IdResponse<Message>>(input, ct)
            .Returns(new IdResponse<Message>(messageId));

        // Act
        var result = await UpdateMessageEndpoint.Handle(
            conversationId,
            messageId,
            new UpdateMessageBody("Corrected"),
            _bus,
            ct
        );

        // Assert
        result.ShouldBeOfType<Ok<IdResponse<Message>>>().Value?.Id.ShouldBe(messageId);
    }
}
