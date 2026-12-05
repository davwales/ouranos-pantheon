using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.CreateConversation.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Folders;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Loras;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Traits;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.CreateConversation;

public sealed class CreateConversationHandler
    : IPantheonHandler<CreateConversationInput, CreateConversationResponse>
{
    private readonly ILogger<CreateConversationHandler> _logger;
    private readonly HermesDbContext _dbContext;

    public CreateConversationHandler(
        ILogger<CreateConversationHandler> logger,
        HermesDbContext dbContext
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);

        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task<CreateConversationResponse> Handle(
        CreateConversationInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle create conversation command '{@command}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        Guard.Against.Null(command.Messages, nameof(command.Messages));

        var conversationId = DatabaseExtensions.CreateId<Conversation>();

        var messages = command
            .Messages.Select(
                (m, index) =>
                    Message.Create(
                        m.Id,
                        conversationId,
                        m.Content,
                        m.Role,
                        index,
                        m.Parts?.Select(MessagePartMapping.ToEntity),
                        m.ParentId
                    )
            )
            .ToList();

        await PersonaValidation.ValidatePersonaExistsAsync(
            _dbContext,
            command.PersonaId,
            cancellationToken
        );

        await ModelConfigValidation.ValidateModelConfigExistsAsync(
            _dbContext,
            command.ModelConfigId,
            cancellationToken
        );

        var traits = await TraitValidation.LoadByIdsAsync(
            _dbContext,
            command.TraitIds,
            cancellationToken
        );

        var loras = await LoraValidation.LoadByIdsAsync(
            _dbContext,
            command.LoraIds,
            cancellationToken
        );

        var folder = await FolderValidation.ValidateFolderExistsAsync(
            _dbContext,
            command.FolderId,
            cancellationToken
        );

        await ToolSetValidation.ValidateToolSetExistsAsync(
            _dbContext,
            command.ToolSetId,
            cancellationToken
        );

        var conversation = Conversation.Create(
            conversationId,
            command.PersonaId,
            command.ModelConfigId,
            messages,
            traits,
            command.Name,
            command.IsPublic,
            folderId: command.FolderId,
            folder: folder,
            reasoningEffort: command.ReasoningEffort,
            loras: loras,
            toolSetId: command.ToolSetId,
            activeMessageId: command.ActiveMessageId
        );

        if (
            command.InputTokenCount.HasValue
            && command.OutputTokenCount.HasValue
            && command.TotalTokenCount.HasValue
        )
        {
            conversation.RecordTokenUsage(
                command.InputTokenCount.Value,
                command.OutputTokenCount.Value,
                command.TotalTokenCount.Value
            );
        }

        await _dbContext.Conversations.AddAsync(conversation, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(
            "Successfully handled create conversation request for conversation '{conversationId}'.",
            conversation.Id
        );
        return new CreateConversationResponse(conversation.Id, conversation.Name);
    }
}
