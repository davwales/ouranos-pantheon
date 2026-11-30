using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.PublicMode;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Hermes.Features.Images.UploadImage;

public static class UploadImageEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/hermes/images", Handle).WithTags("Hermes.Images").DisabledInPublicMode();
    }

    internal static async Task<IResult> Handle(
        UploadImageInput input,
        IMessageBus bus,
        CancellationToken ct
    )
    {
        var result = await bus.InvokeAsync<UploadImageResponse>(input, ct);
        return Results.Created($"/api/hermes/images/{result.ImageId}", result);
    }
}
