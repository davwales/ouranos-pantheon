using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage;

/// <summary>
/// Corrects one message where it stands. The other messages stay as they are, including any the
/// client has not seen.
/// </summary>
public sealed class UpdateMessageHandler : IPantheonHandler<UpdateMessageInput, IdResponse<Message>>
{
    private readonly ILogger<UpdateMessageHandler> _logger;
    private readonly HermesDbContext _dbContext;

    public UpdateMessageHandler(ILogger<UpdateMessageHandler> logger, HermesDbContext dbContext)
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);

        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task<IdResponse<Message>> Handle(
        UpdateMessageInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle update message command '{@command}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        var conversation = await _dbContext
            .Conversations.Include(c => c.Messages.Where(m => m.Id == command.MessageId))
                .ThenInclude(m => m.Parts)
            .FirstOrDefaultAsync(c => c.Id == command.ConversationId, cancellationToken);

        Guard.Against.NotFound(command.ConversationId, conversation);

        conversation.UpdateMessage(
            command.MessageId,
            command.Content,
            command.Parts?.Select(MessagePartMapping.ToEntity)
        );

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Successfully updated message '{messageId}'.", command.MessageId);
        return new IdResponse<Message>(command.MessageId);
    }
}
