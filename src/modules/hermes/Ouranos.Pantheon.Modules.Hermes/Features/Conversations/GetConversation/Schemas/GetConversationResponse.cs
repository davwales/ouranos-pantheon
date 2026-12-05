using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Folders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GetConversation.Schemas;

/// <param name="Messages">Every message on any branch, each after its parent.</param>
/// <param name="ActiveMessageId">
/// The message whose branch is shown. While a reply is being generated it is the message being
/// answered, even when it already has other replies.
/// </param>
/// <param name="HasActiveRun">
/// A reply is being generated right now; follow it with the run stream.
/// </param>
public sealed record GetConversationResponse(
    Id<Conversation> Id,
    string Name,
    bool IsPublic,
    Id<Folder>? FolderId,
    ReasoningEffort? ReasoningEffort,
    Id<ToolSet>? ToolSetId,
    GetConversationPersonaResponse Persona,
    GetConversationModelResponse Model,
    List<GetConversationTraitResponse> Traits,
    List<GetConversationLoraResponse> Loras,
    List<GetConversationMessageResponse> Messages,
    Id<Message>? ActiveMessageId,
    GetConversationTokenUsageResponse? TokenUsage,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    bool HasActiveRun
);
