using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName;

public static class GenerateConversationNameEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/hermes/conversations/{conversationId}/name", Handle)
            .WithTags("Hermes.Conversations")
            .DisabledInPublicMode();
    }

    internal static async Task<IResult> Handle(
        Id<Conversation> conversationId,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var input = new GenerateConversationNameInput(conversationId);
        return Results.Ok(await bus.InvokeAsync<GenerateConversationNameResponse>(input, ct));
    }
}
