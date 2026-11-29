using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;

public sealed record UploadImageResponse(Id<GeneratedImage> ImageId);
