using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;

/// <param name="PositionId">The buy position that is still held, in full or in part.</param>
/// <param name="Quantity">Units not sold yet, including those in a pending sell.</param>
/// <param name="HeldSince">When the buy was recorded; when it filled is not known.</param>
/// <param name="SellPrice">Price to list at now; null when the symbol has no price.</param>
/// <param name="CutPrice">Market price below which the position is cut once its grace period is over.</param>
/// <param name="MarketPrice">Volume-weighted median of recent trades.</param>
/// <param name="UnrealizedProfit">Profit after tax if every held unit sold at the market price.</param>
/// <param name="UnrealizedReturn">The unrealized profit as a fraction of the cost.</param>
/// <param name="ListedPositionId">The newest pending sell linked to this buy.</param>
/// <param name="ListedPrice">Price of that pending sell.</param>
/// <param name="ListedQuantity">Units in all pending sells linked to this buy.</param>
public sealed record PositionExit(
    Id<Position> PositionId,
    Id<Symbol> SymbolId,
    string SymbolName,
    string? SymbolSubcode,
    Id<Strategy>? StrategyId,
    decimal UnitCost,
    decimal Quantity,
    DateTimeOffset HeldSince,
    ExitAction Action,
    decimal? SellPrice,
    decimal CutPrice,
    decimal BreakEvenPrice,
    decimal? MarketPrice,
    decimal? UnrealizedProfit,
    decimal? UnrealizedReturn,
    Id<Position>? ListedPositionId,
    decimal? ListedPrice,
    decimal ListedQuantity
);
