using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage;

public static class DeleteMessageEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapDelete("/api/hermes/conversations/{conversationId}/messages/{messageId}", Handle)
            .WithTags("Hermes.Conversations")
            .DisabledInPublicMode();
    }

    internal static async Task<IResult> Handle(
        Id<Conversation> conversationId,
        Id<Message> messageId,
        Id<Message> lastMessageId,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var input = new DeleteMessageInput(conversationId, messageId, lastMessageId);
        return Results.Ok(await bus.InvokeAsync<IdResponse<Message>>(input, ct));
    }
}
