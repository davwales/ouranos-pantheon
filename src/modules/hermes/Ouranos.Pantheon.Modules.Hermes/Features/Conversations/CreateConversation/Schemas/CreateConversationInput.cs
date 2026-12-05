using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Folders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Loras;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Traits;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.CreateConversation.Schemas;

public sealed record CreateConversationInput(
    Id<Persona> PersonaId,
    Id<ModelConfig> ModelConfigId,
    Id<Trait>[] TraitIds,
    List<CreateConversationMessageInput> Messages,
    string? Name = null,
    bool IsPublic = true,
    int? InputTokenCount = null,
    int? OutputTokenCount = null,
    int? TotalTokenCount = null,
    Id<Folder>? FolderId = null,
    ReasoningEffort? ReasoningEffort = null,
    Id<Lora>[]? LoraIds = null,
    Id<ToolSet>? ToolSetId = null,
    Id<Message>? ActiveMessageId = null
);
