using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;
using Wolverine;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits;

public static class GetPositionExitsEndpoint
{
    public static void Map(WebApplication app)
    {
        app.MapGet("/api/plutus/positions/exits", Handle).WithTags("Plutus.Positions");
    }

    internal static async Task<IResult> Handle(
        [AsParameters] GetPositionExitsInput input,
        IMessageBus bus,
        CancellationToken ct = default
    )
    {
        return Results.Ok(await bus.InvokeAsync<GetPositionExitsResponse>(input, ct));
    }
}
