using System.Net;
using System.Text.Json.Nodes;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Requests;

namespace Ouranos.Pantheon.Modules.Shared.Contract.Tests.Infra.OuranosMachineLearning.Images;

public sealed class ImageGenerationMappingTests
{
    private static string Completed(string size, string format)
    {
        var content = Convert.ToBase64String([1, 2, 3]);
        return $$"""{"type":"image_generation.completed","b64_json":"{{content}}","seed":7,"size":"{{size}}","output_format":"{{format}}"}""";
    }

    [Fact]
    public async Task ToContent_ShouldRequestOneStreamedUnsavedImageOfTheGivenSize()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(
            new GenerateImageRequest("A fox", 832, 1216, "flux")
        );

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        body["prompt"]!.GetValue<string>().ShouldBe("A fox");
        body["model"]!.GetValue<string>().ShouldBe("flux");
        body["n"]!.GetValue<int>().ShouldBe(1);
        body["size"]!.GetValue<string>().ShouldBe("832x1216");
        body["stream"]!.GetValue<bool>().ShouldBeTrue();
        body["save"]!.GetValue<bool>().ShouldBeFalse();
        body["previews"]!.GetValue<bool>().ShouldBeFalse();
    }

    [Fact]
    public async Task ToContent_WhenEditing_ShouldSendTheImagesWithoutAStrengthOrSize()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(
            new EditImageRequest(
                "A fox at night",
                [1, 2, 3],
                [
                    [4, 5],
                ],
                "flux"
            )
        );

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        body["prompt"]!.GetValue<string>().ShouldBe("A fox at night");
        body["model"]!.GetValue<string>().ShouldBe("flux");
        body["image"]!.GetValue<string>().ShouldBe(Convert.ToBase64String([1, 2, 3]));
        body["reference_images"]
            .ShouldNotBeNull()
            .AsArray()
            .Select(i => i!.GetValue<string>())
            .ShouldBe([Convert.ToBase64String([4, 5])]);
        body.AsObject().ContainsKey("strength").ShouldBeFalse();
        body["n"]!.GetValue<int>().ShouldBe(1);
        body["stream"]!.GetValue<bool>().ShouldBeTrue();
        body["save"]!.GetValue<bool>().ShouldBeFalse();
        body["previews"]!.GetValue<bool>().ShouldBeFalse();
        body.AsObject().ContainsKey("size").ShouldBeFalse();
    }

    [Fact]
    public async Task ToContent_WhenAnimating_ShouldSendTheImageModelAndFrames()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(
            new AnimateImageRequest("The fox looks around", [1, 2, 3], "wan", 49)
        );

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        body["prompt"]!.GetValue<string>().ShouldBe("The fox looks around");
        body["model"]!.GetValue<string>().ShouldBe("wan");
        body["image"]!.GetValue<string>().ShouldBe(Convert.ToBase64String([1, 2, 3]));
        body["frames"]!.GetValue<int>().ShouldBe(49);
        body["stream"]!.GetValue<bool>().ShouldBeTrue();
        body["save"]!.GetValue<bool>().ShouldBeFalse();
        body["previews"]!.GetValue<bool>().ShouldBeFalse();
    }

    [Fact]
    public async Task ToContent_WhenAnimatingWithoutFrames_ShouldLeaveThemToOuranosMl()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(
            new AnimateImageRequest("The fox looks around", [1], "wan")
        );

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        body["frames"].ShouldBeNull();
    }

    [Fact]
    public async Task ToContent_WhenLorasAreGiven_ShouldSendThemTyped()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(
            new GenerateImageRequest(
                "A fox",
                832,
                1216,
                Loras: [new ImageLoraRequest("detail", 0.8f)]
            )
        );

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        var lora = body["loras"]
            .ShouldNotBeNull()
            .AsArray()
            .ShouldHaveSingleItem()
            .ShouldNotBeNull();
        lora["name"]!.GetValue<string>().ShouldBe("detail");
        lora["weight"]!.GetValue<float>().ShouldBe(0.8f);
    }

    [Fact]
    public async Task ToContent_WhenEditingWithoutLorasOrReferences_ShouldSendEmptyLists()
    {
        // Act
        using var content = ImageGenerationMapping.ToContent(new EditImageRequest("A fox", [1]));

        // Assert
        var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
        body["loras"].ShouldNotBeNull().AsArray().ShouldBeEmpty();
        body["reference_images"].ShouldNotBeNull().AsArray().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("png", "image/png")]
    [InlineData("JPG", "image/jpeg")]
    [InlineData("webp", "image/webp")]
    public void ToEvent_WhenImageIsCompleted_ShouldDecodeItAndItsMediaType(
        string format,
        string mediaType
    )
    {
        // Act
        var imageEvent = ImageGenerationMapping.ToEvent(
            ImageGenerationEventTypes.Completed,
            Completed("64x32", format)
        );

        // Assert
        var completed = imageEvent.ShouldBeOfType<ImageGenerationCompletedDto>();
        completed.Content.ShouldBe(new byte[] { 1, 2, 3 });
        completed.MediaType.ShouldBe(mediaType);
        completed.Width.ShouldBe(64);
        completed.Height.ShouldBe(32);
        completed.Seed.ShouldBe(7);
    }

    [Theory]
    [InlineData("64", "png")]
    [InlineData("axb", "png")]
    [InlineData("64x32", "tiff")]
    public void ToEvent_WhenImageIsUnreadable_ShouldThrow(string size, string format)
    {
        // Act & Assert
        Should
            .Throw<OuranosMlRequestException>(() =>
                ImageGenerationMapping.ToEvent(
                    ImageGenerationEventTypes.Completed,
                    Completed(size, format)
                )
            )
            .Type.ShouldBe("invalid_image");
    }

    [Theory]
    [InlineData("queued", ImageGenerationStage.Queued)]
    [InlineData("loading_model", ImageGenerationStage.LoadingModel)]
    [InlineData("generating", ImageGenerationStage.Generating)]
    public void ToEvent_WhenTheStageChanges_ShouldReturnTheStage(
        string stage,
        ImageGenerationStage expected
    )
    {
        // Act
        var imageEvent = ImageGenerationMapping.ToEvent(
            ImageGenerationEventTypes.Status,
            $$"""{"type":"image_generation.status","stage":"{{stage}}","waiting_gens":1}"""
        );

        // Assert
        imageEvent.ShouldBe(new ImageGenerationStatusDto(expected));
    }

    [Fact]
    public void ToEvent_WhenThereIsProgress_ShouldReturnTheFractionAndPreview()
    {
        // Act
        var imageEvent = ImageGenerationMapping.ToEvent(
            ImageGenerationEventTypes.Progress,
            $$"""{"type":"image_generation.progress","percent":0.9,"total_percent":0.5,"preview_b64":"{{Convert.ToBase64String([7, 8])}}"}"""
        );

        // Assert
        var progress = imageEvent.ShouldBeOfType<ImageGenerationProgressDto>();
        progress.Fraction.ShouldBe(0.5);
        progress.Preview.ShouldBe(new byte[] { 7, 8 });
    }

    [Fact]
    public void ToEvent_WhenProgressHasNoPreview_ShouldReturnOnlyTheFraction()
    {
        // Act
        var imageEvent = ImageGenerationMapping.ToEvent(
            ImageGenerationEventTypes.Progress,
            """{"type":"image_generation.progress","total_percent":1.2,"preview_b64":null}"""
        );

        // Assert
        var progress = imageEvent.ShouldBeOfType<ImageGenerationProgressDto>();
        progress.Fraction.ShouldBe(1);
        progress.Preview.ShouldBeNull();
    }

    [Theory]
    [InlineData("image_generation.status", """{"stage":"warming_up"}""")]
    [InlineData("image_generation.other", "{}")]
    public void ToEvent_WhenTheEventOrStageIsUnknown_ShouldReturnNull(string eventType, string data)
    {
        // Act
        var imageEvent = ImageGenerationMapping.ToEvent(eventType, data);

        // Assert
        imageEvent.ShouldBeNull();
    }

    [Fact]
    public async Task ToContent_WhenPreviewsAreRequested_ShouldAskForThem()
    {
        // Act
        using var generate = ImageGenerationMapping.ToContent(
            new GenerateImageRequest("A fox", 64, 64, Previews: true)
        );
        using var edit = ImageGenerationMapping.ToContent(
            new EditImageRequest("A fox", [1], Previews: true)
        );
        using var animate = ImageGenerationMapping.ToContent(
            new AnimateImageRequest("It runs", [1], "wan", Previews: true)
        );

        // Assert
        foreach (var content in new[] { generate, edit, animate })
        {
            var body = JsonNode.Parse(await content.ReadAsStringAsync()).ShouldNotBeNull();
            body["previews"]!.GetValue<bool>().ShouldBeTrue();
        }
    }

    [Fact]
    public async Task ToExceptionAsync_WhenBodyIsNotJson_ShouldUseTheStatus()
    {
        // Arrange
        using var response = new HttpResponseMessage(HttpStatusCode.BadGateway)
        {
            Content = new StringContent("<html>Bad gateway</html>"),
        };

        // Act
        var exception = await ImageGenerationMapping.ToExceptionAsync(
            response,
            CancellationToken.None
        );

        // Assert
        exception.Type.ShouldBe("http_error");
        exception.Message.ShouldBe("OuranosMl returned 502.");
        exception.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
    }
}
