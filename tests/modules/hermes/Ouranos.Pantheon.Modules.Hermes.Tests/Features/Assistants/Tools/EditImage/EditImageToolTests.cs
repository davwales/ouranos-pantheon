using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.EditImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Tools.EditImage;

public sealed class EditImageToolTests
{
    private readonly IOuranosMachineLearningClient _mlClient =
        Substitute.For<IOuranosMachineLearningClient>();
    private readonly string _dbName = Guid.NewGuid().ToString();

    private EditImageTool CreateTool(HermesImageGenerationOptions? imageOptions = null)
    {
        return new EditImageTool(
            Substitute.For<ILogger<EditImageTool>>(),
            _mlClient,
            DbContextExtensions.MockFactory<HermesDbContext>(_dbName),
            Options.Create(
                new HermesOptions
                {
                    ImageGeneration = imageOptions ?? new HermesImageGenerationOptions(),
                }
            )
        );
    }

    private static Id<GeneratedImage> IdFor(int number)
    {
        return new Id<GeneratedImage>(
            $"{number}{number}{number}{number}{number}{number}00-0000-4000-8000-000000000000"
        );
    }

    private async Task<ConversationImage> SaveImageAsync(int number, byte[] content)
    {
        var image = GeneratedImage.Create(
            IdFor(number),
            content,
            "image/png",
            64,
            64,
            $"Prompt {number}",
            "flux"
        );
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        await dbContext.GeneratedImages.AddAsync(image);
        await dbContext.SaveChangesAsync();
        return new ConversationImage(image.Id, image.Prompt);
    }

    private static HermesChatContext ContextWith(
        IReadOnlyList<ConversationImage> images,
        ConversationImage? attached = null,
        IReadOnlyList<ImageLora>? loras = null
    )
    {
        return new HermesChatContext(
            null,
            loras ?? [],
            new ConversationImages(images, attached, images.Count > 0 ? images[^1] : null)
        );
    }

    private void SetupStream(params ImageGenerationEventDto[] events)
    {
        _mlClient
            .StreamImageEditAsync(Arg.Any<EditImageRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => ToAsync(events));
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

    private EditImageRequest ReceivedRequest()
    {
        var call = _mlClient
            .ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == nameof(_mlClient.StreamImageEditAsync));
        return (EditImageRequest)call.GetArguments()[0]!;
    }

    [Fact]
    public async Task InvokeAsync_WhenImageIsEdited_ShouldSaveItWithItsSourceAndReturnIt()
    {
        // Arrange
        var source = await SaveImageAsync(1, [9, 9]);
        SetupStream(
            new ImageGenerationCompletedDto([1, 2, 3], "image/png", 832, 1216, 7),
            new ImageGenerationDoneDto("flux")
        );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"prompt":" A fox at night "}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeFalse();
        var image = result.Image.ShouldNotBeNull();
        result.Output.ShouldBe(
            $"Edited image img_111111 into image img_{image.Id.Replace("-", "")[..6]}. {EditImageTool.ShownOutput}"
        );
        image.AltText.ShouldBe("A fox at night");
        image.Width.ShouldBe(832);

        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        var saved = dbContext.GeneratedImages.Single(i => i.Id != source.Id);
        saved.Id.Value.ShouldBe(image.Id);
        saved.SourceImageId.ShouldBe(source.Id);
        saved.Prompt.ShouldBe("A fox at night");
        saved.Seed.ShouldBe(7);

        var request = ReceivedRequest();
        request.Prompt.ShouldBe("A fox at night");
        request.Image.ShouldBe(new byte[] { 9, 9 });
        request.ReferenceImages.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenUserAttachedAnImageTheModelLeftOut_ShouldEditItWithTheNamedAsReference()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"prompt":"A fox","images":["img_222222"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedRequest();
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldBe([new byte[] { 2 }]);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheModelPlacedTheAttachedImage_ShouldKeepItsOrder()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"prompt":"Add the fox","images":["img_222222","img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedRequest();
        request.Image.ShouldBe(new byte[] { 2 });
        request.ReferenceImages.ShouldBe([new byte[] { 1 }]);
    }

    [Fact]
    public async Task InvokeAsync_WhenThePromptNamesImages_ShouldSendThemAndNameThemByPosition()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        var third = await SaveImageAsync(3, [3]);
        SetupStream(
            new ImageGenerationCompletedDto([7], "image/png", 64, 64, 1),
            new ImageGenerationDoneDto("flux")
        );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([first, second, third]),
            """{"prompt":"Put the owl from img_333333 next to the fox in IMG_111111","images":["img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedRequest();
        request.Prompt.ShouldBe("Put the owl from image 2 next to the fox in image 1");
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldBe([new byte[] { 3 }]);
        result.Image.ShouldNotBeNull().AltText.ShouldBe(request.Prompt);
    }

    [Fact]
    public async Task InvokeAsync_WhenMoreImagesAreNamedThanTheModelTakes_ShouldSendTheFirst()
    {
        // Arrange
        var images = new List<ConversationImage>();
        for (var number = 1; number <= EditImageTool.MaxImages + 1; number++)
        {
            images.Add(await SaveImageAsync(number, [(byte)number]));
        }

        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith(images),
            JsonSerializer.Serialize(new { prompt = "A fox", images = images.Select(i => i.Ref) }),
            CancellationToken.None
        );

        // Assert
        var request = ReceivedRequest();
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldNotBeNull().Count.ShouldBe(EditImageTool.MaxImages - 1);
    }

    [Theory]
    [InlineData("img_111111")]
    [InlineData("111111")]
    [InlineData("image IMG_111111")]
    public async Task InvokeAsync_WhenAnImageIsNamed_ShouldEditIt(string imageRef)
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second]),
            $$"""{"prompt":"A fox","images":["{{imageRef}}"]}""",
            CancellationToken.None
        );

        // Assert
        ReceivedRequest().Image.ShouldBe(new byte[] { 1 });
    }

    [Fact]
    public async Task InvokeAsync_WhenNoImageIsNamed_ShouldEditTheLatest()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second]),
            """{"prompt":"A fox"}""",
            CancellationToken.None
        );

        // Assert
        ReceivedRequest().Image.ShouldBe(new byte[] { 2 });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("None")]
    [InlineData("null")]
    public async Task InvokeAsync_WhenImageIsLeftOutInWords_ShouldEditTheLatest(string? imageRef)
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second]),
            JsonSerializer.Serialize(new { prompt = "A fox", images = new[] { imageRef } }),
            CancellationToken.None
        );

        // Assert
        ReceivedRequest().Image.ShouldBe(new byte[] { 2 });
    }

    [Theory]
    [InlineData("img_333333")]
    [InlineData("image 1")]
    [InlineData("the fox")]
    public async Task InvokeAsync_WhenNamedImageIsUnknown_ShouldFailListingTheImages(
        string imageRef
    )
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([first, second]),
            $$"""{"prompt":"A fox","images":["{{imageRef}}"]}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldContain(
            "use one of img_111111 (\"Prompt 1\"), img_222222 (\"Prompt 2\")"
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
            """{"prompt":"A fox"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(EditImageTool.NoSourceOutput);
        _mlClient.ReceivedCalls().ShouldBeEmpty();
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
            """{"prompt":"A fox"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image edited: image img_111111 is no longer available.");
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenPromptIsBlank_ShouldFailWithoutCallingOuranosMl()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"prompt":"  "}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(EditImageTool.EmptyPromptOutput);
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenLorasAreActive_ShouldSendThemAndPrependTheirTriggerPhrases()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([source], loras: [new ImageLora("pixel-art", 0.8f, "pixel art")]),
            """{"prompt":"A fox"}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedRequest();
        request.Prompt.ShouldBe("pixel art, A fox");
        request.Loras.ShouldBe([new ImageLoraRequest("pixel-art", 0.8f)]);
    }

    [Fact]
    public async Task InvokeAsync_WhenOuranosMlFails_ShouldReturnItsReasonAndSaveNothing()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        _mlClient
            .StreamImageEditAsync(Arg.Any<EditImageRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                ToAsync([], new OuranosMlRequestException("invalid_image", "Unreadable image."))
            );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"prompt":"A fox"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image generated: Unreadable image.");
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
    [InlineData(true)]
    [InlineData(false)]
    public void IsAvailable_ShouldFollowTheEnabledOption(bool isEnabled)
    {
        // Arrange
        var tool = CreateTool(new HermesImageGenerationOptions { IsEnabled = isEnabled });

        // Act & Assert
        tool.IsAvailable(ContextWith([])).ShouldBe(isEnabled);
    }

    [Fact]
    public void ParametersSchema_ShouldAskForAnInstructionAndImageIds()
    {
        // Arrange
        var tool = CreateTool();

        // Act
        using var schema = JsonDocument.Parse(tool.ParametersSchema.ToString());

        // Assert
        var properties = schema.RootElement.GetProperty("properties");
        properties
            .GetProperty("prompt")
            .GetProperty("description")
            .GetString()
            .ShouldNotBeNull()
            .ShouldContain("only what to change");
        properties
            .GetProperty("images")
            .GetProperty("items")
            .GetProperty("type")
            .GetString()
            .ShouldBe("string");
        properties.TryGetProperty("change", out _).ShouldBeFalse();
    }
}
