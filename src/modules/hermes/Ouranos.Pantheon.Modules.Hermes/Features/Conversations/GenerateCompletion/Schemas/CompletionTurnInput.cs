using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;

/// <summary>
/// The place of a saved conversation's turn among its messages. The client chooses the ids, so
/// its messages and the saved ones stay the same without waiting for the turn to end.
/// </summary>
public sealed record CompletionTurnInput(
    // The message the reply answers, the chat's last. It is saved under ParentId unless it
    // already is saved: a regenerated reply answers a message that has replies.
    Id<Message> MessageId,
    Id<Message>? ParentId,
    Id<Message> ReplyId
);
