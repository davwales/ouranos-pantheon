using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;

public sealed record GenerateCompletionInput(
    ConversationInput Conversation,
    Id<Conversation>? ConversationId = null,
    // How many messages the chat holds, the new user message included. The turn is saved from
    // that position on, replacing what a retried turn saved there. Null appends to what is saved.
    int? MessageCount = null
);
