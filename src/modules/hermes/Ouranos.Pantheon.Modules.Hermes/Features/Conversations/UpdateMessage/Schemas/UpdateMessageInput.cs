using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;

public sealed record UpdateMessageInput(
    Id<Conversation> ConversationId,
    Id<Message> MessageId,
    string Content,
    IReadOnlyList<MessagePartDto>? Parts = null
);
