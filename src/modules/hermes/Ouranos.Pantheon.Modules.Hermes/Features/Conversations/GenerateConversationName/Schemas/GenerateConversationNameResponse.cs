using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName.Schemas;

/// <param name="Name">The conversation's name after the request, generated or not.</param>
/// <param name="IsGenerated">
/// False when the name was left as it was: the model failed or returned nothing, there was
/// nothing to name, or the conversation was renamed while the name was being generated.
/// </param>
public sealed record GenerateConversationNameResponse(
    Id<Conversation> Id,
    string Name,
    bool IsGenerated
);
