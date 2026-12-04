using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Tools.GenerateImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateCompletion.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Assistants;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;
using Ouranos.Pantheon.Tests.Utils.NSubstitute;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Tools.GenerateImage;

public sealed class GenerateImageToolTests
{
    private static readonly List<ImageLoraRequest> NoLoras = [];

    private static readonly HermesChatContext Context = new(null, [], ConversationImages.Empty);

    private readonly IOuranosMachineLearningClient _mlClient =
        Substitute.For<IOuranosMachineLearningClient>();
    private readonly string _dbName = Guid.NewGuid().ToString();

    private GenerateImageTool CreateTool(HermesImageGenerationOptions? imageOptions = null)
    {
        return new GenerateImageTool(
            Substitute.For<ILogger<GenerateImageTool>>(),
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

    private void SetupStream(params ImageGenerationEventDto[] events)
    {
        _mlClient
            .StreamImageGenerationAsync(
                Arg.Any<GenerateImageRequest>(),
                Arg.Any<CancellationToken>()
            )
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

    [Fact]
    public async Task InvokeAsync_WhenImageIsGenerated_ShouldSaveItAndReturnTheImage()
    {
        // Arrange
        SetupStream(
            new ImageGenerationCompletedDto([1, 2, 3], "image/png", 1216, 832, 42),
            new ImageGenerationDoneDto("flux")
        );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            Context,
            """{"prompt":"  A red fox  ","orientation":"Landscape"}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeFalse();
        var image = result.Image.ShouldNotBeNull();
        var imageRef = $"img_{image.Id.Replace("-", "")[..6]}";
        result.Output.ShouldBe(
            $"Created image {imageRef}. To show anyone or anything in it again, list {imageRef} in images. {GenerateImageTool.ShownOutput}"
        );
        image.Width.ShouldBe(1216);
        image.Height.ShouldBe(832);
        image.AltText.ShouldBe("A red fox");
        image.Url.ShouldBe($"/api/hermes/images/{image.Id}");

        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        var saved = dbContext.GeneratedImages.Single();
        saved.Id.Value.ShouldBe(image.Id);
        saved.Content.ShouldBe(new byte[] { 1, 2, 3 });
        saved.Prompt.ShouldBe("A red fox");
        saved.Model.ShouldBe("flux");
        saved.Seed.ShouldBe(42);

        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                ArgExtensions.IsEquivalent(
                    new GenerateImageRequest("A red fox", 1216, 832, null, NoLoras)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(null, 1024, 1024)]
    [InlineData("\"Portrait\"", 832, 1216)]
    public async Task InvokeAsync_WhenOrientationIsGiven_ShouldRequestItsSize(
        string? orientation,
        int width,
        int height
    )
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool(new HermesImageGenerationOptions { Model = "flux" });

        // Act
        await tool.InvokeAsync(
            Context,
            $$"""{"prompt":"A fox","orientation":{{orientation ?? "null"}}}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                ArgExtensions.IsEquivalent(
                    new GenerateImageRequest("A fox", width, height, "flux", NoLoras)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenSizesAreConfigured_ShouldRequestTheConfiguredSize()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("sd15"));
        var tool = CreateTool(
            new HermesImageGenerationOptions { PortraitSize = new HermesImageSize(512, 768) }
        );

        // Act
        await tool.InvokeAsync(
            Context,
            """{"prompt":"A fox","orientation":"Portrait"}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                ArgExtensions.IsEquivalent(
                    new GenerateImageRequest("A fox", 512, 768, null, NoLoras)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenPromptIsBlank_ShouldFailWithoutCallingOuranosMl()
    {
        // Arrange
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            Context,
            """{"prompt":"   ","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(GenerateImageTool.EmptyPromptOutput);
        _mlClient
            .DidNotReceive()
            .StreamImageGenerationAsync(
                Arg.Any<GenerateImageRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenPromptIsTooLong_ShouldCapIt()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool(new HermesImageGenerationOptions { MaxPromptLength = 5 });

        // Act
        await tool.InvokeAsync(
            Context,
            """{"prompt":"A red fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                Arg.Is<GenerateImageRequest>(r => r.Prompt == "A red"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenTheCapFallsMidWord_ShouldCapOnTheWordBoundary()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool(new HermesImageGenerationOptions { MaxPromptLength = 12 });

        // Act
        await tool.InvokeAsync(
            Context,
            """{"prompt":"A red, fluffy fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                Arg.Is<GenerateImageRequest>(r => r.Prompt == "A red"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenLorasAreActive_ShouldSendThemAndPrependTheirTriggerPhrasesToTheRequestPromptOnly()
    {
        // Arrange
        SetupStream(
            new ImageGenerationCompletedDto([1], "image/png", 1024, 1024, null),
            new ImageGenerationDoneDto("flux")
        );

        var tool = CreateTool();

        var context = new HermesChatContext(
            null,
            [new ImageLora("add-detail", 0.8f, "detailed"), new ImageLora("pixel-art", 1f)],
            ConversationImages.Empty
        );

        // Act
        var result = await tool.InvokeAsync(
            context,
            """{"prompt":"A fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                ArgExtensions.IsEquivalent(
                    new GenerateImageRequest(
                        "detailed, A fox",
                        1024,
                        1024,
                        null,
                        new List<ImageLoraRequest> { new("add-detail", 0.8f), new("pixel-art", 1f) }
                    )
                ),
                Arg.Any<CancellationToken>()
            );

        result.Image.ShouldNotBeNull().AltText.ShouldBe("A fox");
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        dbContext.GeneratedImages.Single().Prompt.ShouldBe("A fox");
    }

    [Fact]
    public async Task InvokeAsync_WhenPromptIsTooLongWithLoras_ShouldCapOnlyThePrompt()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool(new HermesImageGenerationOptions { MaxPromptLength = 5 });
        var context = new HermesChatContext(
            null,
            [new ImageLora("detail", -0.25f, "fine detail")],
            ConversationImages.Empty
        );

        // Act
        await tool.InvokeAsync(
            context,
            """{"prompt":"A red fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                Arg.Is<GenerateImageRequest>(r => r.Prompt == "fine detail, A red"),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvokeAsync_WhenOuranosMlFails_ShouldReturnItsReasonAndSaveNothing()
    {
        // Arrange
        _mlClient
            .StreamImageGenerationAsync(
                Arg.Any<GenerateImageRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
                ToAsync(
                    [],
                    new OuranosMlRequestException(
                        "not_configured",
                        "SwarmUI is not configured.",
                        HttpStatusCode.ServiceUnavailable
                    )
                )
            );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            Context,
            """{"prompt":"A fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image generated: SwarmUI is not configured.");
        result.Image.ShouldBeNull();
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        dbContext.GeneratedImages.ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenStreamHasNoImage_ShouldFail()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            Context,
            """{"prompt":"A fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe(GenerateImageTool.NoImageOutput);
    }

    [Fact]
    public async Task InvokeAsync_WhenCancelled_ShouldThrowAndSaveNothing()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        var act = async () =>
            await tool.InvokeAsync(Context, """{"prompt":"A fox","orientation":null}""", cts.Token);

        // Assert
        await act.ShouldThrowAsync<OperationCanceledException>();
        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        dbContext.GeneratedImages.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsAvailable_ShouldFollowTheEnabledOption(bool isEnabled)
    {
        // Arrange
        var tool = CreateTool(new HermesImageGenerationOptions { IsEnabled = isEnabled });

        // Act & Assert
        tool.IsAvailable(Context).ShouldBe(isEnabled);
    }

    [Fact]
    public void Tool_ShouldDeliverAtMostOneImagePerReply()
    {
        // Arrange & Act & Assert
        CreateTool().IsSingleDeliveryPerReply.ShouldBeTrue();
    }

    [Fact]
    public void ParametersSchema_ShouldAskForAPromptAndImageIds()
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
            .ShouldContain("only what changes");
        // Models write arguments in order, so the images are decided before the prompt.
        properties.EnumerateObject().First().Name.ShouldBe("images");
        properties
            .GetProperty("images")
            .GetProperty("items")
            .GetProperty("type")
            .GetString()
            .ShouldBe("string");
    }

    [Fact]
    public async Task InvokeAsync_WhenThePromptAlreadyHasATriggerPhrase_ShouldNotRepeatIt()
    {
        // Arrange
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();
        var context = new HermesChatContext(
            null,
            [new ImageLora("pixel-art", 1f, "Pixel Art")],
            ConversationImages.Empty
        );

        // Act
        await tool.InvokeAsync(
            context,
            """{"prompt":"pixel art of a fox","orientation":null}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                Arg.Is<GenerateImageRequest>(r => r.Prompt == "pixel art of a fox"),
                Arg.Any<CancellationToken>()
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

    private void SetupEditStream(params ImageGenerationEventDto[] events)
    {
        _mlClient
            .StreamImageEditAsync(Arg.Any<EditImageRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => ToAsync(events));
    }

    private EditImageRequest ReceivedEditRequest()
    {
        var call = _mlClient
            .ReceivedCalls()
            .Single(c => c.GetMethodInfo().Name == nameof(_mlClient.StreamImageEditAsync));
        return (EditImageRequest)call.GetArguments()[0]!;
    }

    private void ShouldHaveDrawnFromScratch()
    {
        _mlClient
            .ReceivedCalls()
            .ShouldHaveSingleItem()
            .GetMethodInfo()
            .Name.ShouldBe(nameof(_mlClient.StreamImageGenerationAsync));
    }

    [Fact]
    public async Task InvokeAsync_WhenAnImageIsListed_ShouldEditItAndSaveTheResultWithItsSource()
    {
        // Arrange
        var source = await SaveImageAsync(1, [9, 9]);
        SetupEditStream(
            new ImageGenerationCompletedDto([1, 2, 3], "image/png", 832, 1216, 7),
            new ImageGenerationDoneDto("flux")
        );
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([source]),
            """{"prompt":" Make it night ","images":["img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeFalse();
        var image = result.Image.ShouldNotBeNull();
        var imageRef = $"img_{image.Id.Replace("-", "")[..6]}";
        result.Output.ShouldBe(
            $"Edited image img_111111 into image {imageRef}. To show anyone or anything in it again, list {imageRef} in images. {GenerateImageTool.ShownOutput}"
        );
        image.AltText.ShouldBe("Make it night");
        image.Width.ShouldBe(832);

        await using var dbContext = DbContextExtensions.Mock<HermesDbContext>(_dbName);
        var saved = dbContext.GeneratedImages.Single(i => i.Id != source.Id);
        saved.Id.Value.ShouldBe(image.Id);
        saved.SourceImageId.ShouldBe(source.Id);
        saved.Prompt.ShouldBe("Make it night");
        saved.Seed.ShouldBe(7);

        var request = ReceivedEditRequest();
        request.Prompt.ShouldBe("Make it night");
        request.Image.ShouldBe(new byte[] { 9, 9 });
        request.ReferenceImages.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("img_111111")]
    [InlineData("111111")]
    [InlineData("image IMG_111111")]
    public async Task InvokeAsync_WhenAnImageIsListedLoosely_ShouldEditIt(string imageRef)
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second]),
            $$"""{"prompt":"A fox","images":["{{imageRef}}"]}""",
            CancellationToken.None
        );

        // Assert
        ReceivedEditRequest().Image.ShouldBe(new byte[] { 1 });
    }

    [Fact]
    public async Task InvokeAsync_WhenTheUserAttachedAnImage_ShouldEditItWithoutItBeingListed()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"prompt":"The dog surfing a big wave"}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedEditRequest();
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenTheUserAttachedAnImageTheModelLeftOut_ShouldEditItWithTheListedAsReference()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"prompt":"A fox","images":["img_222222"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedEditRequest();
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldBe([new byte[] { 2 }]);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheModelPlacedTheAttachedImage_ShouldKeepItsOrder()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        var second = await SaveImageAsync(2, [2]);
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first, second], attached: first),
            """{"prompt":"Add the fox","images":["img_222222","img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedEditRequest();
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
        SetupEditStream(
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
        var request = ReceivedEditRequest();
        request.Prompt.ShouldBe("Put the owl from image 2 next to the fox in image 1");
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldBe([new byte[] { 3 }]);
        result.Image.ShouldNotBeNull().AltText.ShouldBe(request.Prompt);
    }

    [Fact]
    public async Task InvokeAsync_WhenMoreImagesAreListedThanTheModelTakes_ShouldSendTheFirst()
    {
        // Arrange
        var images = new List<ConversationImage>();
        for (var number = 1; number <= GenerateImageTool.MaxImages + 1; number++)
        {
            images.Add(await SaveImageAsync(number, [(byte)number]));
        }

        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith(images),
            JsonSerializer.Serialize(new { prompt = "A fox", images = images.Select(i => i.Ref) }),
            CancellationToken.None
        );

        // Assert
        var request = ReceivedEditRequest();
        request.Image.ShouldBe(new byte[] { 1 });
        request.ReferenceImages.ShouldNotBeNull().Count.ShouldBe(GenerateImageTool.MaxImages - 1);
    }

    [Fact]
    public async Task InvokeAsync_WhenNoImageIsListedInAChatWithImages_ShouldDrawFromScratch()
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first]),
            """{"prompt":"A castle"}""",
            CancellationToken.None
        );

        // Assert
        ShouldHaveDrawnFromScratch();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("None")]
    [InlineData("null")]
    public async Task InvokeAsync_WhenImagesAreLeftOutInWords_ShouldDrawFromScratch(
        string? imageRef
    )
    {
        // Arrange
        var first = await SaveImageAsync(1, [1]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([first]),
            JsonSerializer.Serialize(new { prompt = "A castle", images = new[] { imageRef } }),
            CancellationToken.None
        );

        // Assert
        ShouldHaveDrawnFromScratch();
    }

    [Theory]
    [InlineData("img_333333")]
    [InlineData("image 1")]
    [InlineData("the fox")]
    public async Task InvokeAsync_WhenAListedImageIsUnknown_ShouldFailListingTheImages(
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
        result.Output.ShouldStartWith("No image generated: ");
        result.Output.ShouldContain(
            "use one of img_111111 (\"Prompt 1\"), img_222222 (\"Prompt 2\")"
        );
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenAListedImageWasPurged_ShouldFail()
    {
        // Arrange
        var purged = new ConversationImage(IdFor(1), "A fox");
        var tool = CreateTool();

        // Act
        var result = await tool.InvokeAsync(
            ContextWith([purged]),
            """{"prompt":"A fox","images":["img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        result.IsError.ShouldBeTrue();
        result.Output.ShouldBe("No image generated: image img_111111 is no longer available.");
        _mlClient.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WhenLorasAreActiveAndAnImageIsListed_ShouldSendThemAndPrependTheirTriggerPhrases()
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool();

        // Act
        await tool.InvokeAsync(
            ContextWith([source], loras: [new ImageLora("pixel-art", 0.8f, "pixel art")]),
            """{"prompt":"A fox","images":["img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        var request = ReceivedEditRequest();
        request.Prompt.ShouldBe("pixel art, A fox");
        request.Loras.ShouldBe([new ImageLoraRequest("pixel-art", 0.8f)]);
    }

    private sealed class RecordingProgress : IProgress<AssistantToolProgress>
    {
        public List<AssistantToolProgress> Reported { get; } = [];

        public void Report(AssistantToolProgress value)
        {
            Reported.Add(value);
        }
    }

    [Fact]
    public async Task InvokeAsync_WhenOuranosMlReportsProgress_ShouldReportItsStageFractionAndPreview()
    {
        // Arrange
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];
        SetupStream(
            new ImageGenerationStatusDto(ImageGenerationStage.LoadingModel),
            new ImageGenerationProgressDto(0.25, null),
            new ImageGenerationProgressDto(0.5, png),
            new ImageGenerationProgressDto(0.75, [1, 2, 3]),
            new ImageGenerationCompletedDto([1], "image/png", 64, 64, 1),
            new ImageGenerationDoneDto("flux")
        );
        var tool = CreateTool();
        var progress = new RecordingProgress();

        // Act
        await tool.InvokeAsync(Context, """{"prompt":"A fox"}""", progress, CancellationToken.None);

        // Assert
        progress.Reported.ShouldBe([
            new AssistantToolProgress("Loading model"),
            new AssistantToolProgress("Generating", 0.25),
            new AssistantToolProgress(
                "Generating",
                0.5,
                $"data:image/png;base64,{Convert.ToBase64String(png)}"
            ),
            new AssistantToolProgress("Generating", 0.75),
        ]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvokeAsync_ShouldAskForPreviewsWhenTheyAreEnabled(bool previews)
    {
        // Arrange
        var source = await SaveImageAsync(1, [1]);
        SetupStream(new ImageGenerationDoneDto("flux"));
        SetupEditStream(new ImageGenerationDoneDto("flux"));
        var tool = CreateTool(new HermesImageGenerationOptions { Previews = previews });

        // Act
        await tool.InvokeAsync(Context, """{"prompt":"A fox"}""", CancellationToken.None);
        await tool.InvokeAsync(
            ContextWith([source]),
            """{"prompt":"A fox","images":["img_111111"]}""",
            CancellationToken.None
        );

        // Assert
        _mlClient
            .Received(1)
            .StreamImageGenerationAsync(
                Arg.Is<GenerateImageRequest>(r => r.Previews == previews),
                Arg.Any<CancellationToken>()
            );
        ReceivedEditRequest().Previews.ShouldBe(previews);
    }
}
