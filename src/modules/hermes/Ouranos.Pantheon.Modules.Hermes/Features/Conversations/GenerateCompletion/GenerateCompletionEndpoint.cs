using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Runs;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Ouranos.Pantheon.Modules.Shared.Contract.API;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion;

public static class GenerateCompletionEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/hermes/conversations/completions/stream", Handle)
            .WithTags("Hermes.Conversations")
            .DisabledInPublicMode<GenerateCompletionInput>(input =>
                input.ConversationId is not null
            );
    }

    // A saved conversation's turn runs apart from this request, which only follows it: a
    // disconnect ends the stream, not the turn. An unsaved chat has nothing to come back to, so
    // its turn still lives and dies with the request.
    internal static async Task Handle(
        GenerateCompletionInput input,
        IMessageBus bus,
        [FromServices] ConversationRuns runs,
        HttpContext httpContext,
        CancellationToken ct
    )
    {
        var stream = input.ConversationId is { } conversationId
            ? runs.Start(conversationId, input).ReadAsync(ct)
            : await bus.InvokeAsync<IAsyncEnumerable<AssistantEvent>>(input, ct);

        await SseWriter.WriteStreamAsync(httpContext.Response, stream, ct);
    }
}
