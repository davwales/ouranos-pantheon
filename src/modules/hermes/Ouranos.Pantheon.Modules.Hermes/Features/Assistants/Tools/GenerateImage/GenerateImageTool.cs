using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage;

/// <summary>
/// Draws an image. Without images it draws the prompt from scratch; with images it follows the
/// prompt as an instruction on them, changing the first and taking people, objects or styles
/// from the rest. An image the user attached is always one of them. The result then keeps the
/// first image's shape: small models fill in an orientation even when they only edit.
/// </summary>
public sealed class GenerateImageTool(
    ILogger<GenerateImageTool> logger,
    IOuranosMachineLearningClient mlClient,
    IDbContextFactory<HermesDbContext> dbContextFactory,
    IOptions<HermesOptions> options
) : ImageTool<GenerateImageArguments>(logger, dbContextFactory, options)
{
    public const string ToolName = "generate_image";

    // The image model takes six images at most.
    public const int MaxImages = 6;

    private readonly IOuranosMachineLearningClient _mlClient = Guard.Against.Null(mlClient);

    public override string Name => ToolName;

    public override string Description => """
        Draw an image and show it to the user.
        With images it works from them: it can change one, show its people, things or places again in a new scene, or combine several into one picture. Without images it draws the prompt from scratch and nothing carries over: anyone drawn before will look different.
        An image the user attaches to their message is used automatically.
        For "more like this", use the prompt "Show the same subject in the same style in a new pose, angle and moment".
        The image is shown to the user automatically; never add links or markdown images to your reply.
        """;

    protected override async ValueTask<AssistantToolResult> ExecuteAsync(
        IConversationScope context,
        GenerateImageArguments arguments,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    )
    {
        var prompt = CapPrompt(arguments.Prompt);
        if (prompt is null)
        {
            return new AssistantToolResult(EmptyPromptOutput, IsError: true);
        }

        var sources = FindSources(context.Images, arguments.Images, prompt, out var unknownImage);
        if (unknownImage is not null)
        {
            return new AssistantToolResult($"No image generated: {unknownImage}", IsError: true);
        }

        return sources.Count == 0
            ? await DrawAsync(context, prompt, arguments.Orientation, progress, cancellationToken)
            : await DrawFromAsync(context, prompt, sources, progress, cancellationToken);
    }

    private async Task<AssistantToolResult> DrawAsync(
        IConversationScope context,
        string prompt,
        ImageOrientation? orientation,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    )
    {
        var size = SizeFor(orientation ?? ImageOrientation.Square);

        return await DeliverAsync(
            _mlClient.StreamImageGenerationAsync(
                new GenerateImageRequest(
                    WithTriggerPhrases(prompt, context.ImageLoras),
                    size.Width,
                    size.Height,
                    Options.Model,
                    ToLoraRequests(context.ImageLoras),
                    Options.Previews
                ),
                cancellationToken
            ),
            prompt,
            source: null,
            change: string.Empty,
            progress,
            cancellationToken
        );
    }

    private async Task<AssistantToolResult> DrawFromAsync(
        IConversationScope context,
        string prompt,
        List<ConversationImage> sources,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    )
    {
        var sourceIds = sources.Select(s => s.Id).ToList();

        await using var dbContext = await DbContextFactory.CreateDbContextAsync(cancellationToken);
        var contents = await dbContext
            .GeneratedImages.AsNoTracking()
            .Where(i => sourceIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Content })
            .ToDictionaryAsync(i => i.Id, i => i.Content, cancellationToken);

        if (sources.FirstOrDefault(s => !contents.ContainsKey(s.Id)) is { } missing)
        {
            return new AssistantToolResult(
                $"No image generated: image {missing.Ref} is no longer available.",
                IsError: true
            );
        }

        // The image model knows its images only by position.
        var instruction = context.Images.ReplaceMentions(prompt, image =>
            sources.IndexOf(image) is var index and >= 0 ? $"image {index + 1}" : image.Ref
        );

        return await DeliverAsync(
            _mlClient.StreamImageEditAsync(
                new EditImageRequest(
                    WithTriggerPhrases(instruction, context.ImageLoras),
                    contents[sources[0].Id],
                    [.. sources.Skip(1).Select(s => contents[s.Id])],
                    Options.Model,
                    ToLoraRequests(context.ImageLoras),
                    Options.Previews
                ),
                cancellationToken
            ),
            instruction,
            sources[0],
            "Edited",
            progress,
            cancellationToken
        );
    }

    protected override string HowToReuse(string imageRef)
    {
        return $"To show anyone or anything in it again, list {imageRef} in images.";
    }

    /// <summary>
    /// The images to work from, the one to change first: those the model listed, those the prompt
    /// mentions and the one the user attached. Empty when the image is drawn from scratch.
    /// </summary>
    private static List<ConversationImage> FindSources(
        ConversationImages images,
        IReadOnlyList<string>? listed,
        string prompt,
        out string? unknownImage
    )
    {
        unknownImage = null;
        var sources = new List<ConversationImage>();
        foreach (var imageRef in listed ?? [])
        {
            if (IsOmitted(imageRef))
            {
                continue;
            }

            if (images.FindByRef(imageRef) is not { } named)
            {
                unknownImage = UnknownImage(imageRef, images);
                return [];
            }

            sources.Add(named);
        }

        // An image the instruction mentions has to reach the image model even when the model
        // left it out of the list.
        sources.AddRange(images.FindMentioned(prompt));

        // The user attached an image to have it used, so it is the one to change unless the
        // model placed it itself.
        if (images.Attached is { } attached && !sources.Contains(attached))
        {
            sources.Insert(0, attached);
        }

        return [.. sources.Distinct().Take(MaxImages)];
    }

    private HermesImageSize SizeFor(ImageOrientation orientation)
    {
        return orientation switch
        {
            ImageOrientation.Portrait => Options.PortraitSize,
            ImageOrientation.Landscape => Options.LandscapeSize,
            _ => Options.SquareSize,
        };
    }
}
