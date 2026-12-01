using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.AnimateImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.AnimateImage;

/// <summary>
/// Turns an earlier image into a short clip that starts from it (image-to-video). The clip is an
/// animated image, so it is stored and shown like any other image. The source is the image the
/// user attached, else the one the model names, else the latest.
/// </summary>
public sealed class AnimateImageTool(
    ILogger<AnimateImageTool> logger,
    IOuranosMachineLearningClient mlClient,
    IDbContextFactory<HermesDbContext> dbContextFactory,
    IOptions<HermesOptions> options
) : ImageTool<AnimateImageArguments>(logger, dbContextFactory, options)
{
    public const string ToolName = "animate_image";

    public const string EmptyMotionOutput =
        "No image animated: the motion was empty. Describe what should move.";

    public const string NoSourceOutput = "No image animated: there is no image to animate yet.";

    private readonly IOuranosMachineLearningClient _mlClient = Guard.Against.Null(mlClient);

    public override string Name => ToolName;

    public override string Description => """
        Turn an earlier image into a short animated clip that starts from it.
        Use it when the user asks to animate an image, bring it to life, or make a video or GIF of it.
        The clip is shown to the user automatically; never add links or markdown images to your reply.
        """;

    public override bool IsAvailable(IConversationScope context)
    {
        return base.IsAvailable(context) && !string.IsNullOrWhiteSpace(Options.Animation.Model);
    }

    protected override async ValueTask<AssistantToolResult> ExecuteAsync(
        IConversationScope context,
        AnimateImageArguments arguments,
        IProgress<AssistantToolProgress> progress,
        CancellationToken cancellationToken
    )
    {
        var motion = CapPrompt(arguments.Motion);
        if (motion is null)
        {
            return new AssistantToolResult(EmptyMotionOutput, IsError: true);
        }

        var model = Options.Animation.Model;
        if (string.IsNullOrWhiteSpace(model))
        {
            return new AssistantToolResult(
                "No image animated: animation is not set up.",
                IsError: true
            );
        }

        var source = FindSource(context.Images, arguments.Image, out var unknownImage);
        if (unknownImage is not null)
        {
            return new AssistantToolResult($"No image animated: {unknownImage}", IsError: true);
        }

        if (source is null)
        {
            return new AssistantToolResult(NoSourceOutput, IsError: true);
        }

        var content = await LoadContentAsync(source, cancellationToken);
        if (content is null)
        {
            return new AssistantToolResult(
                $"No image animated: image {source.Ref} is no longer available.",
                IsError: true
            );
        }

        // The clip keeps its source's prompt so a later edit still knows what the image shows.
        var prompt = source.Prompt.Length == 0 ? motion : $"{source.Prompt} Motion: {motion}";

        return await DeliverAsync(
            _mlClient.StreamImageAnimationAsync(
                new AnimateImageRequest(
                    motion,
                    content,
                    model,
                    Options.Animation.Frames,
                    Options.Previews
                ),
                cancellationToken
            ),
            prompt,
            source,
            "Animated",
            progress,
            cancellationToken
        );
    }
}
