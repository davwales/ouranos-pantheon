using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateConversation.Schemas;

public sealed record UpdateConversationMessageInput(
    // Chosen by the client, so that it can name a message's parent before either is saved.
    Id<Message> Id,
    string Content,
    Role Role,
    IReadOnlyList<MessagePartDto>? Parts = null,
    Id<Message>? ParentId = null
);
