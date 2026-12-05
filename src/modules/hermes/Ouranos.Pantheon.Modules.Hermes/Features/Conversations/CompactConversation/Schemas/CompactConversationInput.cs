using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.CompactConversation.Schemas;

/// <param name="Messages">The shown branch, which the summary is added to.</param>
/// <param name="SummaryMessageId">
/// For a saved conversation: the id the client gave the summary.
/// </param>
/// <param name="ParentMessageId">
/// For a saved conversation: the message the summary follows, the branch's last.
/// </param>
public sealed record CompactConversationInput(
    Id<Conversation>? ConversationId,
    string ModelIdentifier,
    string PersonaName,
    string PersonaDescription,
    List<CompactConversationMessageInput> Messages,
    Id<Message>? SummaryMessageId = null,
    Id<Message>? ParentMessageId = null
);
