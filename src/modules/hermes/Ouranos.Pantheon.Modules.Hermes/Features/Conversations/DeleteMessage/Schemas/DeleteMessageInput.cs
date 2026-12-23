using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage.Schemas;

/// <param name="LastMessageId">
/// The newest message the client expects to be deleted: the message itself, or the newest one that
/// follows it.
/// </param>
public sealed record DeleteMessageInput(
    Id<Conversation> ConversationId,
    Id<Message> MessageId,
    Id<Message> LastMessageId
);
