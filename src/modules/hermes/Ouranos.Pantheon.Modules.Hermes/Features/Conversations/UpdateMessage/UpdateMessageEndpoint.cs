using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage;

public static class UpdateMessageEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPut("/api/hermes/conversations/{conversationId}/messages/{messageId}", Handle)
            .WithTags("Hermes.Conversations")
            .DisabledInPublicMode();
    }

    internal static async Task<IResult> Handle(
        Id<Conversation> conversationId,
        Id<Message> messageId,
        UpdateMessageBody body,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var input = new UpdateMessageInput(conversationId, messageId, body.Content, body.Parts);
        return Results.Ok(await bus.InvokeAsync<IdResponse<Message>>(input, ct));
    }
}
