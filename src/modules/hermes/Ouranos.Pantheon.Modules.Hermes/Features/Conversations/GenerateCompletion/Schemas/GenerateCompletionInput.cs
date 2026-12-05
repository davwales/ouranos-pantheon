using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;

/// <param name="Turn">
/// Required with a conversation id: where the turn is saved among the conversation's messages.
/// </param>
public sealed record GenerateCompletionInput(
    ConversationInput Conversation,
    Id<Conversation>? ConversationId = null,
    CompletionTurnInput? Turn = null
);
