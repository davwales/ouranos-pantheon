using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GetConversation.Schemas;

public sealed record GetConversationMessageResponse(
    Id<Message> Id,
    string Content,
    Role Role,
    int SortOrder,
    IReadOnlyList<MessagePartDto> Parts,
    Id<Message>? ParentId
);
