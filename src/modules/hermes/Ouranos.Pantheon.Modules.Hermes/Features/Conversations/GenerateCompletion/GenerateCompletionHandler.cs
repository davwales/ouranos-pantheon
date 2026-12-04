using System.Runtime.CompilerServices;
using System.Text.Json;
using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.ToolSources;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.ToolSources.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Loras;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.SystemPrompt;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion;

public sealed class GenerateCompletionHandler
    : IPantheonStreamHandler<GenerateCompletionInput, AssistantEvent>
{
    public const string ToolInstructions = "You can call tools. Never name tools in your reply.";

    public const string UploadedPhotoHint =
        "a photo the user uploaded. You cannot see it, but your image tools can: never describe it or "
        + "guess what it shows, and pass on only what the user asks for.";

    public const string ImageListHeader =
        "Images in this chat, for \"images\" when a new picture shows the same person, thing or place "
        + "again:";

    private const int MaxListedPromptLength = 160;

    private readonly ILogger<GenerateCompletionHandler> _logger;
    private readonly IDbContextFactory<HermesDbContext> _dbContextFactory;
    private readonly ToolSetResolver _toolSetResolver;
    private readonly AssistantToolLoop<HermesChatContext> _loop;

    public GenerateCompletionHandler(
        ILogger<GenerateCompletionHandler> logger,
        IOuranosMachineLearningClient ouranosMachineLearningClient,
        IDbContextFactory<HermesDbContext> dbContextFactory,
        ToolSetResolver toolSetResolver
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(ouranosMachineLearningClient);
        Guard.Against.Null(dbContextFactory);
        Guard.Against.Null(toolSetResolver);

        _logger = logger;
        _dbContextFactory = dbContextFactory;
        _toolSetResolver = toolSetResolver;
        _loop = new AssistantToolLoop<HermesChatContext>(logger, ouranosMachineLearningClient);
    }

    public async IAsyncEnumerable<AssistantEvent> Handle(
        GenerateCompletionInput command,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle generate completion query '{@query}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        // The user's message is saved before the reply starts, so a reload or another device
        // shows it while the turn is still running.
        int? replySortOrder = command.ConversationId is { } conversationId
            ? await SaveUserMessageAsync(conversationId, command, cancellationToken)
            : null;

        var model = command.Conversation.Model;

        var images = await LoadImagesAsync(command.Conversation.Messages, cancellationToken);
        var loras = await LoadImageLorasAsync(command.Conversation.LoraIds, cancellationToken);

        var context = new HermesChatContext(command.ConversationId, loras, images);

        var toolSet = await _toolSetResolver.ResolveAsync(
            command.Conversation.ToolSetId,
            context,
            cancellationToken
        );

        var systemPrompt = ComposeSystemPrompt(command.Conversation);
        var instructions = ComposeInstructions(systemPrompt, toolSet);

        yield return new AssistantInstructionsEvent(instructions);

        var prompt = new AssistantPrompt(
            model.ModelIdentifier,
            systemPrompt,
            model.Temperature,
            model.MaxTokens ?? ModelDefaults.MaxTokens,
            command.Conversation.ReasoningEffort,
            MaxToolRounds: toolSet.Limits.MaxToolRounds ?? ModelDefaults.MaxToolRounds,
            MaxToolCallsPerRound: toolSet.Limits.MaxToolCallsPerRound
                ?? ModelDefaults.MaxToolCallsPerRound,
            MaxToolOutputCharacters: toolSet.Limits.MaxToolOutputCharacters
                ?? ModelDefaults.MaxToolOutputCharacters
        );

        var reply = new MessagePartsBuilder();
        AssistantUsageEvent? usage = null;

        try
        {
            await foreach (
                var assistantEvent in _loop.RunAsync(
                    prompt,
                    instructions,
                    BuildInput(
                        command.Conversation.Messages,
                        images,
                        prompt.MaxToolOutputCharacters,
                        listsImages: toolSet.Tools.Any(t => t.Name == GenerateImageTool.ToolName)
                    ),
                    toolSet.Tools,
                    context,
                    cancellationToken
                )
            )
            {
                yield return assistantEvent;

                if (assistantEvent is AssistantErrorEvent)
                {
                    yield break;
                }

                if (assistantEvent is AssistantUsageEvent usageEvent)
                {
                    usage = usageEvent;
                }

                reply.Apply(assistantEvent);
            }
        }
        finally
        {
            // A stopped or failed turn keeps what it produced, as the chat does. The turn's own
            // token may already be cancelled, so the save does not use it.
            if (command.ConversationId is not null && replySortOrder is not null)
            {
                await SaveReplyAsync(
                    command.ConversationId.Value,
                    replySortOrder.Value,
                    reply,
                    usage
                );
            }
        }

        yield return new AssistantDoneEvent();

        _logger.LogDebug("Successfully handled generate completion request.");
    }

    internal static string ComposeSystemPrompt(ConversationInput conversation)
    {
        var builder = new SystemPromptBuilder()
            .WithPersona(
                conversation.Persona.Name,
                conversation.Persona.Description,
                conversation.Persona.Personality,
                conversation.Persona.Scenario
            )
            .WithModel(conversation.Model.SystemPrompt);

        if (conversation.Traits is not null)
        {
            foreach (var trait in conversation.Traits)
            {
                builder.AddTrait(trait.Name, trait.Content);
            }
        }

        return builder.Build();
    }

    internal static string ComposeInstructions(string systemPrompt, ResolvedToolSet toolSet)
    {
        if (toolSet.Tools.Count == 0)
        {
            return systemPrompt;
        }

        return string.IsNullOrWhiteSpace(toolSet.Instructions)
            ? $"{systemPrompt}\n\n{ToolInstructions}"
            : $"{systemPrompt}\n\n{ToolInstructions}\n{toolSet.Instructions}";
    }

    // Earlier tool calls are replayed before the reply that made them so the model can build on
    // what its tools returned; reasoning is not replayed. Images are replayed as their refs, with
    // the prompt of an image the user attached so the model knows what it shows. An uploaded
    // photo has no prompt and the model cannot see it, so it is told not to describe it: a guessed
    // description in an edit instruction makes the image model redraw the photo to match.
    internal static List<ResponseInputItemDto> BuildInput(
        IReadOnlyList<CompletionMessageInput> messages,
        ConversationImages images,
        int maxToolOutputCharacters,
        bool listsImages = false
    )
    {
        var input = new List<ResponseInputItemDto>();

        foreach (var message in messages)
        {
            if (message.Role == Role.Assistant)
            {
                foreach (var call in message.ToolCalls ?? [])
                {
                    // A reply cut off by its token limit leaves a call with half its arguments.
                    // The model server rejects a chat that replays one, so every later turn
                    // would fail.
                    if (!IsJsonObject(call.Arguments))
                    {
                        continue;
                    }

                    var output = call.Output.TruncateWithEllipsis(maxToolOutputCharacters);
                    // An output stored before tools named their image does not carry its ref.
                    if (
                        call.ImageId is { } imageId
                        && images.Find(imageId) is { } image
                        && !output.Contains(image.Ref, StringComparison.Ordinal)
                    )
                    {
                        output = $"{output} It is image {image.Ref}.";
                    }

                    input.Add(
                        new FunctionCallInputItemDto(
                            new FunctionCallDto(call.CallId, call.Name, call.Arguments)
                        )
                    );
                    input.Add(new FunctionCallOutputInputItemDto(call.CallId, output));
                }
            }

            var attachments = (message.Images ?? [])
                .Select(i => images.Find(i.ImageId))
                .OfType<ConversationImage>()
                .Select(DescribeAttachment);
            var content = string.Join('\n', [.. attachments, message.Content]).Trim();

            if (listsImages && message.Role == Role.User && ReferenceEquals(message, messages[^1]))
            {
                content = $"{content}{DescribeImages(messages, images)}";
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            input.Add(new MessageInputItemDto(new MessageDto(content, message.Role.ToRoleDto())));
        }

        return input;
    }

    // A small model builds on the image it made last, or on none, unless it is shown what every
    // image holds at the moment it decides: the calls that drew them are far up the chat by then.
    // The list goes under the newest user message only, so the chat before it stays the same from
    // turn to turn. A photo is listed with what the user said when sharing it ("This is me"),
    // which is all anyone has told the model about it.
    internal static string DescribeImages(
        IReadOnlyList<CompletionMessageInput> messages,
        ConversationImages images
    )
    {
        if (images.Images.Count == 0)
        {
            return string.Empty;
        }

        var sharedWith = new Dictionary<Id<GeneratedImage>, string>();
        foreach (var message in messages.Where(m => m.Role == Role.User))
        {
            foreach (var image in message.Images ?? [])
            {
                sharedWith.TryAdd(image.ImageId, message.Content.Trim());
            }
        }

        var lines = images.Images.Select(image =>
        {
            if (image.Prompt.Length > 0)
            {
                return $"{image.Ref}: \"{image.Prompt.TruncateWithEllipsis(MaxListedPromptLength)}\"";
            }

            // What the user says with the photo they attach now is the request itself, right
            // above the list.
            if (image == images.Attached)
            {
                return $"{image.Ref}: the photo attached to this message, always used; add the other images the picture needs";
            }

            var said = sharedWith.GetValueOrDefault(image.Id, string.Empty);
            return said.Length == 0
                ? $"{image.Ref}: a photo the user shared"
                : $"{image.Ref}: a photo the user shared, saying \"{said.TruncateWithEllipsis(MaxListedPromptLength)}\"";
        });

        return $"\n\n[{ImageListHeader}\n{string.Join('\n', lines)}]";
    }

    private static bool IsJsonObject(string arguments)
    {
        try
        {
            using var document = JsonDocument.Parse(arguments);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string DescribeAttachment(ConversationImage image)
    {
        return image.Prompt.Length == 0
            ? $"[Attached image {image.Ref}: {UploadedPhotoHint}]"
            : $"[Attached image {image.Ref}: \"{image.Prompt}\"]";
    }

    // A LoRA gone from the image server is skipped: OuranosMl rejects unknown LoRAs, which would
    // fail the whole image, and the UI already shows it as unavailable.
    private async Task<List<ImageLora>> LoadImageLorasAsync(
        List<Id<Lora>>? loraIds,
        CancellationToken cancellationToken
    )
    {
        if (loraIds is not { Count: > 0 })
        {
            return [];
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext
            .Loras.AsNoTracking()
            .Where(l =>
                loraIds.Contains(l.Id)
                && dbContext.AvailableLoras.Any(a => a.Identifier == l.Identifier)
            )
            .Select(l => new ImageLora(l.Identifier, l.Weight, l.TriggerPhrase))
            .ToListAsync(cancellationToken);
    }

    private async Task<ConversationImages> LoadImagesAsync(
        IReadOnlyList<CompletionMessageInput> messages,
        CancellationToken cancellationToken
    )
    {
        var referenced = messages.SelectMany(ImageIdsOf).ToList();
        if (referenced.Count == 0)
        {
            return ConversationImages.Empty;
        }

        var ids = referenced.Distinct().ToList();

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);
        var prompts = await dbContext
            .GeneratedImages.AsNoTracking()
            .Where(i => ids.Contains(i.Id))
            .Select(i => new { i.Id, i.Prompt })
            .ToDictionaryAsync(i => i.Id, i => i.Prompt, cancellationToken);

        return ToConversationImages(messages, prompts);
    }

    internal static ConversationImages ToConversationImages(
        IReadOnlyList<CompletionMessageInput> messages,
        IReadOnlyDictionary<Id<GeneratedImage>, string> prompts
    )
    {
        var images = new Dictionary<Id<GeneratedImage>, ConversationImage>();
        ConversationImage? latest = null;
        foreach (var id in messages.SelectMany(ImageIdsOf))
        {
            if (!prompts.TryGetValue(id, out var prompt))
            {
                continue;
            }

            if (!images.TryGetValue(id, out var image))
            {
                image = new ConversationImage(id, prompt);
                images.Add(id, image);
            }

            latest = image;
        }

        var last = messages.Count > 0 ? messages[^1] : null;
        var attached =
            last?.Role == Role.User
                ? (last.Images ?? [])
                    .Select(i => images.GetValueOrDefault(i.ImageId))
                    .FirstOrDefault(i => i is not null)
                : null;

        return new ConversationImages([.. images.Values], attached, latest);
    }

    private static IEnumerable<Id<GeneratedImage>> ImageIdsOf(CompletionMessageInput message)
    {
        foreach (var call in message.ToolCalls ?? [])
        {
            if (call.ImageId is { } imageId)
            {
                yield return imageId;
            }
        }

        foreach (var image in message.Images ?? [])
        {
            yield return image.ImageId;
        }
    }

    /// <summary>
    /// Saves the user message this turn answers and returns the reply's sort order. Whatever was
    /// saved from the turn's position on is replaced, so a retried turn takes the place of the
    /// one it retries instead of following it.
    /// </summary>
    private async Task<int> SaveUserMessageAsync(
        Id<Conversation> conversationId,
        GenerateCompletionInput command,
        CancellationToken cancellationToken
    )
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var saved = await dbContext
            .Conversations.Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);

        Guard.Against.NotFound(conversationId, saved);

        var userInput = command.Conversation.Messages.LastOrDefault() is { Role: Role.User } last
            ? last
            : null;
        var turnMessages = userInput is null ? 0 : 1;
        var replySortOrder = command.MessageCount ?? saved.Messages.Count + turnMessages;
        var turnSortOrder = Guard.Against.Negative(replySortOrder - turnMessages);

        dbContext.Messages.RemoveRange(saved.Messages.Where(m => m.SortOrder >= turnSortOrder));

        if (userInput is not null)
        {
            await dbContext.Messages.AddAsync(
                Message.Create(
                    DatabaseExtensions.CreateId<Message>(),
                    conversationId,
                    userInput.Content,
                    Role.User,
                    turnSortOrder,
                    [.. (userInput.Images ?? []).Select(MessagePartMapping.ToEntity)]
                ),
                cancellationToken
            );
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return replySortOrder;
    }

    private async Task SaveReplyAsync(
        Id<Conversation> conversationId,
        int sortOrder,
        MessagePartsBuilder reply,
        AssistantUsageEvent? usage
    )
    {
        if (!reply.HasAnswer)
        {
            return;
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync();

        var conversation = await dbContext.Conversations.FirstOrDefaultAsync(c =>
            c.Id == conversationId
        );

        Guard.Against.NotFound(conversationId, conversation);

        await dbContext.Messages.AddAsync(
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                reply.Content,
                Role.Assistant,
                sortOrder,
                reply.Build()
            )
        );

        // The total tracks how much of the context window the conversation fills, which after a
        // tool round is the last round's size rather than the sum over rounds.
        if (usage is not null)
        {
            conversation.RecordTokenUsage(
                usage.InputTokens,
                usage.OutputTokens,
                usage.ContextTokens
            );
        }

        await dbContext.SaveChangesAsync();
    }
}
