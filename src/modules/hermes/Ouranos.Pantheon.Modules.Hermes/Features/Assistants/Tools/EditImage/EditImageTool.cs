using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.EditImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.EditImage;

/// <summary>
/// Edits an earlier image as an instruction says, optionally taking people, objects or styles
/// from other images in the chat. The image to change is the one the user attached, else the
/// first the model names, else the latest.
/// </summary>
public sealed class EditImageTool(
    ILogger<EditImageTool> logger,
    IOuranosMachineLearningClient mlClient,
    IDbContextFactory<HermesDbContext> dbContextFactory,
    IOptions<HermesOptions> options
) : ImageTool<EditImageArguments>(logger, dbContextFactory, options)
{
    public const string ToolName = "edit_image";

    // The image model takes six images at most.
    public const int MaxImages = 6;

    public const string NoSourceOutput =
        $"No image edited: there is no image to edit yet. Use {GenerateImageTool.ToolName} to draw one.";

    private readonly IOuranosMachineLearningClient _mlClient = Guard.Against.Null(mlClient);

    public override string Name => ToolName;

    public override string Description => """
        Edit an earlier image or an uploaded photo by instruction, keeping everything the instruction does not mention.
        It can add, remove or replace people and things, change the setting, style, lighting or time of day, and put a person or thing from one image into another.
        Use it when the user attaches an image or asks to change, vary or redo an image, or wants more like it.
        For "more like this", call it with the prompt "Show the same subject in the same style in a new pose, angle and moment".
        The image is shown to the user automatically; never add links or markdown images to your reply.
        """;

    protected override async ValueTask<AssistantToolResult> ExecuteAsync(
        IConversationScope context,
        EditImageArguments arguments,
        CancellationToken cancellationToken
    )
    {
        var prompt = CapPrompt(arguments.Prompt);
        if (prompt is null)
        {
            return new AssistantToolResult(EmptyPromptOutput, IsError: true);
        }

        var images = context.Images;
        var sources = new List<ConversationImage>();
        foreach (var imageRef in arguments.Images ?? [])
        {
            if (IsOmitted(imageRef))
            {
                continue;
            }

            if (images.FindByRef(imageRef) is not { } named)
            {
                return new AssistantToolResult(
                    $"No image edited: {UnknownImage(imageRef, images)}",
                    IsError: true
                );
            }

            sources.Add(named);
        }

        // An image the instruction mentions has to reach the image model even when the model
        // left it out of the list.
        sources.AddRange(images.FindMentioned(prompt));

        // The user attached an image to have it edited, so it is the one to change unless the
        // model placed it itself.
        if (images.Attached is { } attached && !sources.Contains(attached))
        {
            sources.Insert(0, attached);
        }

        if (sources.Count == 0 && images.Latest is { } latest)
        {
            sources.Add(latest);
        }

        if (sources.Count == 0)
        {
            return new AssistantToolResult(NoSourceOutput, IsError: true);
        }

        sources = [.. sources.Distinct().Take(MaxImages)];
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
                $"No image edited: image {missing.Ref} is no longer available.",
                IsError: true
            );
        }

        // The image model knows its images only by position.
        var instruction = images.ReplaceMentions(prompt, image =>
            sources.IndexOf(image) is var index and >= 0 ? $"image {index + 1}" : image.Ref
        );

        return await DeliverAsync(
            _mlClient.StreamImageEditAsync(
                new EditImageRequest(
                    WithTriggerPhrases(instruction, context.ImageLoras),
                    contents[sources[0].Id],
                    [.. sources.Skip(1).Select(s => contents[s.Id])],
                    Options.Model,
                    ToLoraRequests(context.ImageLoras)
                ),
                cancellationToken
            ),
            instruction,
            sources[0],
            "Edited",
            cancellationToken
        );
    }
}
