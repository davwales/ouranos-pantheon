using System.Diagnostics.CodeAnalysis;
using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools;

/// <summary>
/// Base class for the tools that draw an image with OuranosMl, store it and show it to the user.
/// </summary>
public abstract class ImageTool<TArguments>(
    ILogger logger,
    IDbContextFactory<HermesDbContext> dbContextFactory,
    IOptions<HermesOptions> options
) : AssistantTool<IConversationScope, TArguments>(logger)
    where TArguments : class
{
    public const string EmptyPromptOutput =
        "No image generated: the prompt was empty. Describe the image to draw.";

    public const string NoImageOutput = "Image generation finished without an image.";

    public const string ShownOutput = """
        The image is now shown to the user. Do not describe or mention it unless the user asks;
        if your reply is already complete, end it without adding text.
        """;

    private const int MaxListedPromptLength = 60;

    private readonly ILogger _logger = Guard.Against.Null(logger);

    protected IDbContextFactory<HermesDbContext> DbContextFactory { get; } =
        Guard.Against.Null(dbContextFactory);

    protected HermesImageGenerationOptions Options { get; } =
        Guard.Against.Null(options).Value.ImageGeneration;

    public override bool IsSingleDeliveryPerReply => true;

    public override bool IsAvailable(IConversationScope context)
    {
        return Options.IsEnabled;
    }

    // Image tools report progress, so they implement the overload that takes it.
    protected sealed override ValueTask<AssistantToolResult> ExecuteAsync(
        IConversationScope context,
        TArguments arguments,
        CancellationToken cancellationToken
    )
    {
        return ExecuteAsync(context, arguments, NoProgress, cancellationToken);
    }

    protected abstract override ValueTask<AssistantToolResult> ExecuteAsync(
        IConversationScope context,
        TArguments arguments,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// The trimmed prompt capped on a word boundary at the configured length, or null when it is
    /// blank.
    /// </summary>
    protected string? CapPrompt(string prompt)
    {
        prompt = prompt.Trim().TruncateAtWordBoundary(Options.MaxPromptLength);
        return prompt.Length == 0 ? null : prompt;
    }

    /// <summary>
    /// The image a tool works from: the one the user attached, else the one the model named, else
    /// the latest. Null when the chat has none, or when the model named an image the chat does
    /// not have, which <paramref name="unknownImage"/> then explains.
    /// </summary>
    protected static ConversationImage? FindSource(
        ConversationImages images,
        string? name,
        out string? unknownImage
    )
    {
        unknownImage = null;
        if (images.Attached is not null || IsOmitted(name))
        {
            return images.Attached ?? images.Latest;
        }

        var named = images.FindByRef(name);
        if (named is null)
        {
            unknownImage = UnknownImage(name, images);
        }

        return named;
    }

    /// <summary>
    /// Tells the model that <paramref name="name"/> is no image in the chat, and which are.
    /// </summary>
    protected static string UnknownImage(string name, ConversationImages images)
    {
        var known =
            images.Images.Count == 0
                ? "there are no images yet"
                : $"use one of {string.Join(", ", images.Images.Select(Describe))}";
        return $"\"{name}\" is not an image in this chat; {known}.";
    }

    private static string Describe(ConversationImage image)
    {
        var shows =
            image.Prompt.Length == 0
                ? "an uploaded photo"
                : $"\"{image.Prompt.TruncateWithEllipsis(MaxListedPromptLength)}\"";
        return $"{image.Ref} ({shows})";
    }

    // Small models write "None" for an optional string they mean to leave out.
    protected static bool IsOmitted([NotNullWhen(false)] string? imageRef)
    {
        return string.IsNullOrWhiteSpace(imageRef)
            || imageRef.Trim().ToLowerInvariant() is "none" or "null";
    }

    /// <summary>
    /// The image's bytes, or null once it has been purged.
    /// </summary>
    protected async Task<byte[]?> LoadContentAsync(
        ConversationImage image,
        CancellationToken cancellationToken
    )
    {
        await using var dbContext = await DbContextFactory.CreateDbContextAsync(cancellationToken);
        return await dbContext
            .GeneratedImages.AsNoTracking()
            .Where(i => i.Id == image.Id)
            .Select(i => i.Content)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Consumes an OuranosMl image stream, reporting its progress, then stores and returns the
    /// image it produced. <paramref name="change"/> is what was done to
    /// <paramref name="source"/>, such as "Edited".
    /// </summary>
    protected async Task<AssistantToolResult> DeliverAsync(
        IAsyncEnumerable<ImageGenerationEventDto> events,
        string prompt,
        ConversationImage? source,
        string change,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    )
    {
        ImageGenerationCompletedDto? completed = null;
        var model = Options.Model ?? string.Empty;
        try
        {
            await foreach (var imageEvent in events.WithCancellation(cancellationToken))
            {
                switch (imageEvent)
                {
                    case ImageGenerationStatusDto status:
                        progress.Report(new AssistantToolProgress(Describe(status.Stage)));
                        break;
                    case ImageGenerationProgressDto step:
                        progress.Report(
                            new AssistantToolProgress(
                                Describe(ImageGenerationStage.Generating),
                                step.Fraction,
                                ToDataUrl(step.Preview)
                            )
                        );
                        break;
                    case ImageGenerationCompletedDto generated:
                        completed = generated;
                        break;
                    case ImageGenerationDoneDto done:
                        model = done.Model;
                        break;
                }
            }
        }
        catch (OuranosMlRequestException ex)
        {
            _logger.LogWarning(ex, "Image generation failed with '{type}'.", ex.Type);
            return new AssistantToolResult($"No image generated: {ex.Message}", IsError: true);
        }

        if (completed is null)
        {
            return new AssistantToolResult(NoImageOutput, IsError: true);
        }

        var image = GeneratedImage.Create(
            DatabaseExtensions.CreateId<GeneratedImage>(),
            completed.Content,
            completed.MediaType,
            completed.Width,
            completed.Height,
            prompt,
            model,
            completed.Seed,
            source?.Id
        );

        await using var dbContext = await DbContextFactory.CreateDbContextAsync(cancellationToken);
        await dbContext.GeneratedImages.AddAsync(image, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        // The output names the new image, so the model can refer to it for the rest of the chat.
        var imageRef = ConversationImage.RefOf(image.Id);
        var created = source is null
            ? $"Created image {imageRef}."
            : $"{change} image {source.Ref} into image {imageRef}.";
        if (HowToReuse(imageRef) is { } howToReuse)
        {
            created = $"{created} {howToReuse}";
        }

        return new AssistantToolResult(
            $"{created} {ShownOutput}",
            Image: new AssistantImage(
                image.Id.Value,
                $"/api/hermes/images/{image.Id.Value}",
                image.Width,
                image.Height,
                prompt
            )
        );
    }

    /// <summary>
    /// How the model builds on the new image later, added to the output that names it. The
    /// output is replayed for the rest of the chat, right where a model looks when it copies its
    /// earlier calls. Null when later pictures cannot build on what the tool made.
    /// </summary>
    protected virtual string? HowToReuse(string imageRef)
    {
        return null;
    }

    private static string Describe(ImageGenerationStage stage)
    {
        return stage switch
        {
            ImageGenerationStage.Queued => "Queued",
            ImageGenerationStage.LoadingModel => "Loading model",
            ImageGenerationStage.Generating => "Generating",
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null),
        };
    }

    // Previews are small and only matter while the tool runs, so they travel inline instead of
    // being stored.
    private static string? ToDataUrl(byte[]? preview)
    {
        return preview is not null && ImageSignature.MediaTypeOf(preview) is { } mediaType
            ? $"data:{mediaType};base64,{Convert.ToBase64String(preview)}"
            : null;
    }

    // A LoRA only takes effect when its trigger phrase is in the prompt; it goes first, as LoRA
    // authors write it. The stored prompt stays the model's own, so edits and "more like this"
    // don't repeat the phrase.
    protected static string WithTriggerPhrases(string prompt, IReadOnlyList<ImageLora> loras)
    {
        var phrases = loras
            .Select(l => l.TriggerPhrase)
            .OfType<string>()
            .Where(p => !prompt.Contains(p, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return phrases.Count == 0 ? prompt : $"{string.Join(", ", phrases)}, {prompt}";
    }

    protected static List<ImageLoraRequest> ToLoraRequests(IReadOnlyList<ImageLora> loras)
    {
        return [.. loras.Select(l => new ImageLoraRequest(l.Identifier, l.Weight))];
    }
}
