using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;

public sealed record UpdateMessageBody(string Content, IReadOnlyList<MessagePartDto>? Parts = null);
