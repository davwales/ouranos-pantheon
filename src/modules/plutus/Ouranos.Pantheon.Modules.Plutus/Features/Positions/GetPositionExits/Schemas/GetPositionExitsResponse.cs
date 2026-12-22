namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;

/// <param name="Exits">Held positions, the ones that need attention first.</param>
/// <param name="StopLoss">Fall below the unit cost, as a fraction of it, that calls for a cut.</param>
/// <param name="GraceDays">Days a position is held before it can be cut.</param>
public sealed record GetPositionExitsResponse(
    IReadOnlyList<PositionExit> Exits,
    decimal StopLoss,
    int GraceDays
);
