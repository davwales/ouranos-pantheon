using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;

public sealed class UploadImageHandler(
    ILogger<UploadImageHandler> logger,
    HermesDbContext dbContext,
    IOptions<HermesOptions> options
) : IPantheonHandler<UploadImageInput, UploadImageResponse>
{
    private readonly HermesDbContext _dbContext = Guard.Against.Null(dbContext);
    private readonly ILogger<UploadImageHandler> _logger = Guard.Against.Null(logger);
    private readonly HermesImageGenerationOptions _options = Guard
        .Against.Null(options)
        .Value.ImageGeneration;

    public async Task<UploadImageResponse> Handle(
        UploadImageInput command,
        CancellationToken cancellationToken = default
    )
    {
        // The command is not logged whole: it carries the image bytes.
        _logger.LogTrace(
            "Attempting to handle upload image command for a {Width}x{Height} image of {Size} bytes.",
            command.Width,
            command.Height,
            command.Content.Length
        );
        cancellationToken.ThrowIfCancellationRequested();

        if (command.Content.Length > _options.MaxUploadBytes)
        {
            throw new BadRequestException(
                $"The image is larger than the {_options.MaxUploadBytes} byte limit."
            );
        }

        var mediaType = ImageSignature.MediaTypeOf(command.Content)
            ?? throw new BadRequestException("The image must be a PNG, JPEG or WebP file.");

        if (command.Width <= 0 || command.Height <= 0)
        {
            throw new BadRequestException("The image width and height must be positive.");
        }

        var image = GeneratedImage.CreateUploaded(
            DatabaseExtensions.CreateId<GeneratedImage>(),
            command.Content,
            mediaType,
            command.Width,
            command.Height
        );

        await _dbContext.GeneratedImages.AddAsync(image, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(
            "Successfully handled upload image request for image '{imageId}'.",
            image.Id
        );
        return new UploadImageResponse(image.Id);
    }
}
