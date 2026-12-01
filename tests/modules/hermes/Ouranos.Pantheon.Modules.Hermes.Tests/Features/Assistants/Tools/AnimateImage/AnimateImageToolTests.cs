using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.AnimateImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Tools.AnimateImage;

public sealed class AnimateImageToolTests
{
    private const string VideoModel = "wan22_ti2v_5B";

    private readonly IOuranosMachineLearningClient _mlClient =
        Substitute.For<IOuranosMachineLearningClient>();
    private readonly string _dbName = Guid.NewGuid().ToString();

    private AnimateImageTool CreateTool(HermesImageGenerationOptions? imageOptions = null)
    {
        return new AnimateImageTool(
            Substitute.For<ILogger<AnimateImageTool>>(),
            _mlClient,
            DbContextExtensions.MockFactory<HermesDbContext>(_dbName),
            Options.Create(
                new HermesOptions
                {
                    ImageGeneration = imageOptions
                        ?? new HermesImageGenerationOptions
                        {
                            Animation = new HermesImageAnimationOptions { Model = VideoModel },
                        },
                }
            )
        );
    }

    private async Task<ConversationImage> SaveImageAsync(GeneratedImage image)
    {
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        await dbContext.GeneratedImages.AddAsync(image);
        await dbContext.SaveChangesAsync();
        return new ConversationImage(image.Id, image.Prompt);
    }

    private static Id<GeneratedImage> IdFor(int number)
    {
        return new Id<GeneratedImage>(
            $"{number}{number}{number}{number}{number}{number}00-0000-4000-8000-000000000000"
        );
    }

    private Task<ConversationImage> SaveImageAsync(int imageRef, byte[] content)
    {
        return SaveImageAsync(
            GeneratedImage.Create(
                IdFor(imageRef),
                content,
                "image/png",
                64,
                64,
                $"Prompt {imageRef}",
                "flux"
            )
        );
    }

    private static HermesChatContext ContextWith(
        IReadOnlyList<ConversationImage> images,
        ConversationImage? attached = null
    )
    {
        return new HermesChatContext(
            null,
            [],
            new ConversationImages(images, attached, images.Count > 0 ? images[^1] : null)
        );
    }

    private void SetupStream(params ImageGenerationEventDto[] events)
    {
        _mlClient
            .StreamImageAnimationAsync(Arg.Any<AnimateImageRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => ToAsync(events));
    }

    private void SetupClip()
    {
        SetupStream(
            new ImageGenerationCompletedDto([1, 2, 3], "image/webp", 960, 960, 7),
            new ImageGenerationDoneDto(VideoModel)
        );
    }

    private static async IAsyncEnumerable<ImageGenerationEventDto> ToAsync(
        IEnumerable<ImageGenerationEventDto> events,
        Exception? failWith = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        foreach (var imageEvent in events)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield return imageEvent;
        }

        if (failWith is not null)
        {
            throw failWith;
        }
    }

    private AnimateImageRequest ReceivedRequest()
    {
        var call = _mlClient
            .ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == nameof(_mlClient.StreamImageAnimationAsync));
        return (AnimateImageRequest)call.GetArguments()[0]!;
    }

    [Fact]
    public void Constructor_WhenMlClientIsNull_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () =>
            new AnimateImageTool(
                Substitute.For<ILogger<AnimateImageTool>>(),
                null!,
                DbContextExtensions.MockFactory<HermesDbContext>(_dbName),
                Options.Create(new HermesOptions())
            );

        // Assert
        Should.Throw<ArgumentNullException>(act);
    }

    [Fact]
    public async Task InvokeAsync_WhenImageIsAnimated_ShouldSaveTheClipWithItsSourceAndReturnIt()
    {
        // Arrange
        var source = await SaveImageAsync(1, [9, 9]);
        SetupClip();
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":" The fox looks around ","image":null}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeFalse();
        var image = result.Image.ShouldNotBeNull();
        result.Output.ShouldBe(
            $"Animated image img_111111 into image img_{image.Id.Replace("-", "")[..6]}. {AnimateImageTool.ShownOutput}"
        );
        image.AltText.ShouldBe("Prompt 1 Motion: The fox looks around");
        image.Width.ShouldBe(960);

        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        var saved = dbContext.GeneratedImages.Single(i => i.Id != source.Id);
        saved.Id.Value.ShouldBe(image.Id);
        saved.SourceImageId.ShouldBe(source.Id);
        saved.MediaType.ShouldBe("image/webp");
        saved.Model.ShouldBe(VideoModel);

        var request = ReceivedRequest();
        request.Prompt.ShouldBe("The fox looks around");
        request.Image.ShouldBe(new byte[] { 9, 9 });
        request.Model.ShouldBe(VideoModel);
        request.Frames.ShouldBe(49);
        request.Previews.ShouldBeFalse();
    }

    [Fact]
    public async Task InvokeAsync_WhenSourceIsAnUploadedPhoto_ShouldStoreTheMotionAsThePrompt()
    {
        // Arrange
        var photo = await SaveImageAsync(
            GeneratedImage.CreateUploaded(
                new Id<GeneratedImage>(Guid.NewGuid().ToString()),
                [9, 9],
                "image/jpeg",
                64,
                64
            )
        );
        SetupClip();
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([photo], attached: photo),
            """{"motion":"She smiles"}""",
            CancellationToken.None
        );

        // Assert
        result.Image.ShouldNotBeNull().AltText.ShouldBe("She smiles");
    }

    [Fact]
    public async Task InvokeAsync_WhenFramesAreConfigured_ShouldSendThem()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        SetupClip();
        var tool = CreateTool(
            new HermesImageGenerationOptions
            {
                Animation = new HermesImageAnimationOptions { Model = VideoModel, Frames = null },
            }
        );

        // Act
        await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":"It moves"}""",
            CancellationToken.None
        );

        // Assert
        ReceivedRequest().Frames.ShouldBeNull();
    }

    [Fact]
    public async Task InvokeAsync_WhenUserAttachedAnImage_ShouldAnimateItOverTheNamedOne()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupClip();
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"motion":"It moves","image":"img_222222"}""",
            CancellationToken.None
        );

        // Assert
        result.Output.ShouldStartWith("Animated image img_111111 ");
        ReceivedRequest().Image.ShouldBe(new byte[] { 1 });
    }

    [Fact]
    public async Task InvokeAsync_WhenAnImageIsNamed_ShouldAnimateIt()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupClip();
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second]),
            """{"motion":"It moves","image":"img_111111"}""",
            CancellationToken.None
        );

        // Assert
        ReceivedRequest().Image.ShouldBe(new byte[] { 1 });
    }

    [Fact]
    public async Task InvokeAsync_WhenNamedImageIsUnknown_ShouldFailListingTheImages()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":"It moves","image":"img_555555"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(
            "No image animated: \"img_555555\" is not an image in this chat; use one of img_111111 (\"Prompt 1\")."
        );
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenThereAreNoImages_ShouldFail()
    {
        // Arrange
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([]),
            """{"motion":"It moves"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(AnimateImageTool.NoSourceOutput);
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenNamedImageIsUnknown_ShouldListAnUploadedPhotoAsOne()
    {
        // Arrange
        var photo = await SaveImageAsync(
            GeneratedImage.CreateUploaded(IdFor(1), [1], "image/jpeg", 64, 64)
        );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([photo]),
            """{"motion":"It moves","image":"img_555555"}""",
            CancellationToken.None
        );

        // Assert
        result.Output.ShouldEndWith("use one of img_111111 (an uploaded photo).");
    }

    [Fact]
    public async Task InvokeAsync_WhenSourceWasPurged_ShouldFail()
    {
        // Arrange
        var purged = new ConversationImage(IdFor(1), "A fox");
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([purged]),
            """{"motion":"It moves"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image animated: image img_111111 is no longer available.");
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenMotionIsBlank_ShouldFailWithoutCallingOuranosMl()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":"  "}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(AnimateImageTool.EmptyMotionOutput);
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenNoVideoModelIsConfigured_ShouldFailWithoutCallingOuranosMl()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        var tool = CreateTool(new HermesImageGenerationOptions());

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":"It moves"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenOuranosMlFails_ShouldReturnItsReasonAndSaveNothing()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        _mlClient
            .StreamImageAnimationAsync(Arg.Any<AnimateImageRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                ToAsync([], new OuranosMlRequestException("model_not_found", "Model not found."))
            );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"motion":"It moves"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image generated: Model not found.");
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        dbContext.GeneratedImages.Count().ShouldBe(1);
    }

    [Fact]
    public void Tool_ShouldDeliverAtMostOneImagePerReply()
    {
        // Arrange & Act & Assert
        CreateTool().IsSingleDeliveryPerReply.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true, VideoModel, true)]
    [InlineData(false, VideoModel, false)]
    [InlineData(true, null, false)]
    [InlineData(true, " ", false)]
    public void IsAvailable_ShouldNeedImageGenerationAndAVideoModel(
        bool isEnabled,
        string? model,
        bool expected
    )
    {
        // Arrange
        var tool = CreateTool(
            new HermesImageGenerationOptions
            {
                IsEnabled = isEnabled,
                Animation = new HermesImageAnimationOptions { Model = model },
            }
        );

        // Act & Assert
        tool.IsAvailable(ContextWith([])).ShouldBe(expected);
    }

    [Fact]
    public void ParametersSchema_ShouldAskForTheMotion()
    {
        // Arrange
        var tool = CreateTool();

        // Act
        using var schema = JsonDocument.Parse(tool.ParametersSchema.ToString());

        // Assert
        var properties = schema.RootElement.GetProperty("properties");
        properties.TryGetProperty("motion", out _).ShouldBeTrue();
        properties.TryGetProperty("image", out _).ShouldBeTrue();
    }
}
