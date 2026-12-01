using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.API;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.StreamRun;

public static class StreamRunEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/hermes/conversations/{conversationId}/run/stream", Handle)
            .WithTags("Hermes.Conversations");
    }

    /// <summary>
    /// Streams the conversation's running turn from its first event, so a reloaded page or
    /// another device picks it up mid-flight. 404 when no turn is running.
    /// </summary>
    internal static async Task<IResult> Handle(
        Id<Conversation> conversationId,
        [FromServices] ConversationRuns runs,
        HttpContext httpContext,
        CancellationToken ct
    )
    {
        if (runs.Find(conversationId) is not { } run)
        {
            return Results.NotFound();
        }

        await SseWriter.WriteStreamAsync(httpContext.Response, run.ReadAsync(ct), ct);
        return Results.Empty;
    }
}
