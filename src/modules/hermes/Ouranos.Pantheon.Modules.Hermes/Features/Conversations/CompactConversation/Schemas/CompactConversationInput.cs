using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.CompactConversation.Schemas;

public sealed record CompactConversationInput(
    Id<Conversation>? ConversationId,
    string ModelIdentifier,
    string PersonaName,
    string PersonaDescription,
    // The shown branch, which the summary is added to.
    List<CompactConversationMessageInput> Messages,
    // For a saved conversation: the id the client gave the summary and the message it follows,
    // the branch's last.
    Id<Message>? SummaryMessageId = null,
    Id<Message>? ParentMessageId = null
);
