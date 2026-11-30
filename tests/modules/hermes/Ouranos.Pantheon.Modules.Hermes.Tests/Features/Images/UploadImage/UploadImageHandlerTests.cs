using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Images.UploadImage;

public sealed class UploadImageHandlerTests
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    private readonly HermesDbContext _dbContext = DbContextExtensions.Mock<HermesDbContext>();
    private readonly ILogger<UploadImageHandler> _logger = Substitute.For<
        ILogger<UploadImageHandler>
    >();

    private UploadImageHandler CreateHandler(int maxUploadBytes = 1024)
    {
        return new UploadImageHandler(
            _logger,
            _dbContext,
            Options.Create(
                new HermesOptions
                {
                    ImageGeneration = new HermesImageGenerationOptions
                    {
                        MaxUploadBytes = maxUploadBytes,
                    },
                }
            )
        );
    }

    [Fact]
    public void Constructor_WhenLoggerIsNull_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () =>
            new UploadImageHandler(null!, _dbContext, Options.Create(new HermesOptions()));

        // Assert
        Should.Throw<ArgumentNullException>(act);
    }

    [Fact]
    public void Constructor_WhenDbContextIsNull_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => new UploadImageHandler(_logger, null!, Options.Create(new HermesOptions()));

        // Assert
        Should.Throw<ArgumentNullException>(act);
    }

    [Fact]
    public void Constructor_WhenOptionsIsNull_ShouldThrowArgumentNullException()
    {
        // Act
        var act = () => new UploadImageHandler(_logger, _dbContext, null!);

        // Assert
        Should.Throw<ArgumentNullException>(act);
    }

    [Fact]
    public async Task Handle_WhenHappyPath_ShouldStoreThePhotoWithoutAPrompt()
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var result = await handler.Handle(
            new UploadImageInput(Jpeg, 640, 480),
            CancellationToken.None
        );

        // Assert
        var image = await _dbContext.GeneratedImages.SingleAsync();
        image.Id.ShouldBe(result.ImageId);
        image.Content.ShouldBe(Jpeg);
        image.MediaType.ShouldBe("image/jpeg");
        image.Width.ShouldBe(640);
        image.Height.ShouldBe(480);
        image.Prompt.ShouldBeEmpty();
        image.Model.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_WhenImageIsTooLarge_ShouldThrowBadRequestException()
    {
        // Arrange
        var handler = CreateHandler(maxUploadBytes: Jpeg.Length - 1);

        // Act
        var act = () =>
            handler.Handle(new UploadImageInput(Jpeg, 640, 480), CancellationToken.None);

        // Assert
        await act.ShouldThrowAsync<BadRequestException>();
        (await _dbContext.GeneratedImages.AnyAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_WhenFormatIsNotSupported_ShouldThrowBadRequestException()
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var act = () =>
            handler.Handle(new UploadImageInput([.. "GIF89a"u8], 640, 480), CancellationToken.None);

        // Assert
        await act.ShouldThrowAsync<BadRequestException>();
    }

    [Theory]
    [InlineData(0, 480)]
    [InlineData(640, -1)]
    public async Task Handle_WhenSizeIsNotPositive_ShouldThrowBadRequestException(
        int width,
        int height
    )
    {
        // Arrange
        var handler = CreateHandler();

        // Act
        var act = () =>
            handler.Handle(new UploadImageInput(Jpeg, width, height), CancellationToken.None);

        // Assert
        await act.ShouldThrowAsync<BadRequestException>();
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var handler = CreateHandler();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act
        var act = () => handler.Handle(new UploadImageInput(Jpeg, 640, 480), cts.Token);

        // Assert
        await act.ShouldThrowAsync<OperationCanceledException>();
    }
}
