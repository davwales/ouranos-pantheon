using System.ClientModel;
using System.Text;
using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName;

/// <summary>
/// Titles a saved conversation from the start of its shown branch. Naming is best-effort: when
/// the model fails or returns nothing, the conversation keeps the name it has.
/// </summary>
public sealed class GenerateConversationNameHandler(
    ILogger<GenerateConversationNameHandler> logger,
    HermesDbContext dbContext,
    IOuranosMachineLearningClient mlClient,
    IOptions<HermesOptions> options
) : IPantheonHandler<GenerateConversationNameInput, GenerateConversationNameResponse>
{
    private const string TruncationMarker = "…";

    private static readonly char[] TitleDecoration = ['"', '\'', '“', '”', '‘', '’', '`', '*', '.'];

    private readonly ILogger<GenerateConversationNameHandler> _logger = Guard.Against.Null(logger);
    private readonly HermesDbContext _dbContext = Guard.Against.Null(dbContext);
    private readonly IOuranosMachineLearningClient _mlClient = Guard.Against.Null(mlClient);
    private readonly HermesOptions _options = Guard.Against.Null(options).Value;

    public async Task<GenerateConversationNameResponse> Handle(
        GenerateConversationNameInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace(
            "Attempting to handle generate conversation name command '{@command}'.",
            command
        );
        cancellationToken.ThrowIfCancellationRequested();

        var conversation = await _dbContext
            .Conversations.Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == command.ConversationId, cancellationToken);

        Guard.Against.NotFound(command.ConversationId, conversation);

        var replacedName = conversation.Name;
        var name = await GenerateNameAsync(conversation, cancellationToken);

        // Generation takes a while, so the name is applied to the conversation as it is now: one
        // renamed in the meantime keeps the user's name.
        await _dbContext.Entry(conversation).ReloadAsync(cancellationToken);

        var isGenerated = name is not null && conversation.ApplyGeneratedName(name, replacedName);
        if (isGenerated)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        _logger.LogDebug(
            "Successfully handled generate conversation name request for conversation '{conversationId}' (generated: {isGenerated}).",
            conversation.Id,
            isGenerated
        );
        return new GenerateConversationNameResponse(
            conversation.Id,
            conversation.Name,
            isGenerated
        );
    }

    private async Task<string?> GenerateNameAsync(
        Conversation conversation,
        CancellationToken cancellationToken
    )
    {
        var excerpt = ComposeExcerpt(
            conversation.ActiveBranch(),
            _options.EffectiveConversationNameMaxInputCharacters
        );

        if (excerpt.Length == 0)
        {
            return null;
        }

        // The excerpt goes in as one quoted block rather than as chat turns, so the model titles
        // the conversation instead of continuing it.
        var prompt = $"""
            <conversation>
            {excerpt}
            </conversation>

            Title for this conversation:
            """;

        try
        {
            var result = await _mlClient.GenerateResponseAsync(
                _options.EffectiveConversationNameModel,
                _options.EffectiveConversationNameSystemPrompt,
                [new MessageInputItemDto(new MessageDto(prompt, RoleDto.User))],
                maxTokens: _options.EffectiveConversationNameMaxTokens,
                reasoningEffort: _options.ConversationNameReasoningEffort,
                cancellationToken: cancellationToken
            );

            var name = ToName(result.Content);
            if (name is null)
            {
                _logger.LogWarning(
                    "The model returned no name for conversation '{conversationId}'; keeping the current one.",
                    conversation.Id
                );
            }

            return name;
        }
        catch (Exception ex)
            when (ex is HttpRequestException or ClientResultException
                || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            )
        {
            // A model timeout also surfaces as a cancellation; only the caller's token means the
            // request was abandoned, which must propagate.
            _logger.LogWarning(
                ex,
                "Failed to generate a name for conversation '{conversationId}'; keeping the current one.",
                conversation.Id
            );
            return null;
        }
    }

    /// <summary>
    /// The opening of the conversation, which is where its topic is set. Each message gets at
    /// most half the budget, so a long opening message still leaves room for the reply to it.
    /// </summary>
    private static string ComposeExcerpt(List<Message> messages, int maxCharacters)
    {
        var excerpt = new StringBuilder();
        var perMessage = maxCharacters / 2;

        foreach (var message in messages.Where(m => m.Role is Role.User or Role.Assistant))
        {
            var remaining = Math.Min(perMessage, maxCharacters - excerpt.Length);
            if (remaining <= TruncationMarker.Length)
            {
                break;
            }

            var content = message.Content.Trim();
            if (content.Length == 0)
            {
                continue;
            }

            if (content.Length > remaining)
            {
                content = $"{content[..(remaining - TruncationMarker.Length)]}{TruncationMarker}";
            }

            if (excerpt.Length > 0)
            {
                excerpt.Append("\n\n");
            }

            excerpt.Append(message.Role).Append(": ").Append(content);
        }

        return excerpt.ToString();
    }

    /// <summary>
    /// Small models decorate a title with quotes, emphasis or a full stop, or add a line of
    /// explanation after it, however the prompt is worded.
    /// </summary>
    private static string? ToName(string? content)
    {
        var firstLine = content
            ?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();

        return ConversationName.FromText(firstLine?.Trim(TitleDecoration));
    }
}
