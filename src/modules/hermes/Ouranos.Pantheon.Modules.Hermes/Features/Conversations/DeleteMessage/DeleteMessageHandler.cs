using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage;

/// <summary>
/// Deletes one message and what follows it, unless that includes messages the client has not seen.
/// </summary>
public sealed class DeleteMessageHandler : IPantheonHandler<DeleteMessageInput, IdResponse<Message>>
{
    private readonly ILogger<DeleteMessageHandler> _logger;
    private readonly HermesDbContext _dbContext;

    public DeleteMessageHandler(ILogger<DeleteMessageHandler> logger, HermesDbContext dbContext)
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);

        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task<IdResponse<Message>> Handle(
        DeleteMessageInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle delete message command '{@command}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        var conversation = await _dbContext
            .Conversations.Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == command.ConversationId, cancellationToken);

        Guard.Against.NotFound(command.ConversationId, conversation);

        conversation.DeleteMessage(command.MessageId, command.LastMessageId);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Successfully deleted message '{messageId}'.", command.MessageId);
        return new IdResponse<Message>(command.MessageId);
    }
}
