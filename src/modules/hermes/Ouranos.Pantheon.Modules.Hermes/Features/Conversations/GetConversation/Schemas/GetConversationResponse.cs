using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Folders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GetConversation.Schemas;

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
    // Every message on any branch, each after its parent.
    List<GetConversationMessageResponse> Messages,
    // The message whose branch is shown. While a reply is being generated it is the message
    // being answered, even when it already has other replies.
    Id<Message>? ActiveMessageId,
    GetConversationTokenUsageResponse? TokenUsage,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    // A reply is being generated right now; follow it with the run stream.
    bool HasActiveRun
);
