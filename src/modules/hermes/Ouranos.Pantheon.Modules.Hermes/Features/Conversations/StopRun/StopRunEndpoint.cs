using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.StopRun;

public static class StopRunEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/hermes/conversations/{conversationId}/run/stop", Handle)
            .WithTags("Hermes.Conversations")
            .DisabledInPublicMode();
    }

    /// <summary>
    /// Stops the conversation's running turn; what it produced so far is saved. Succeeds when
    /// no turn is running, so a stop that arrives late is not an error.
    /// </summary>
    internal static IResult Handle(
        Id<Conversation> conversationId,
        [FromServices] ConversationRuns runs
    )
    {
        runs.Find(conversationId)?.Stop();
        return Results.NoContent();
    }
}
