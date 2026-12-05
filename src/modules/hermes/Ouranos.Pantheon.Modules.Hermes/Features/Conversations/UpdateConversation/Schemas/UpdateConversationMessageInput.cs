using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateConversation.Schemas;

/// <param name="Id">
/// Chosen by the client, so that it can name a message's parent before either is saved.
/// </param>
public sealed record UpdateConversationMessageInput(
    Id<Message> Id,
    string Content,
    Role Role,
    IReadOnlyList<MessagePartDto>? Parts = null,
    Id<Message>? ParentId = null
);
