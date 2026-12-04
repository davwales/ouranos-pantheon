using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.UpdatePosition.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.UpdatePosition;

public static class UpdatePositionEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapPut("/api/plutus/positions/{positionId}", Handle).WithTags("Plutus.Positions");
    }

    internal static async Task<IResult> Handle(
        Id<Position> positionId,
        UpdatePositionBody body,
        IMessageBus bus,
        IOutputCacheStore outputCacheStore,
        CancellationToken ct
    )
    {
        var input = new UpdatePositionInput(
            positionId,
            body.Cost,
            body.Quantity,
            body.Notes,
            body.TargetPrice
        );
        var result = await bus.InvokeAsync<IdResponse<Position>>(input, ct);

        await outputCacheStore.EvictByTagAsync(RecommendationCache.AllTag, ct);
        return Results.Ok(result);
    }
}
