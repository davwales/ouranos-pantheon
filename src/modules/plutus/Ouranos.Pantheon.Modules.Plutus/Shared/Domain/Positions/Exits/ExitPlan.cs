namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

/// <param name="SellPrice">Price to list at now; null when the symbol has no price.</param>
/// <param name="CutPrice">Market price below which the position is cut once its grace period is over.</param>
/// <param name="BreakEvenPrice">Lowest price that recovers the cost after tax.</param>
public sealed record ExitPlan(
    ExitAction Action,
    decimal? SellPrice,
    decimal CutPrice,
    decimal BreakEvenPrice
);
