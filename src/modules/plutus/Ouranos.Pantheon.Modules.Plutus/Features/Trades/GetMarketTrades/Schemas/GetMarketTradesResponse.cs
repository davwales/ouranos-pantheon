using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Trades.GetMarketTrades.Schemas;

/// <param name="LowPrice">
/// The low end of the usual price range. The cheapest trades are left out, so one mistyped price
/// can't set it.
/// </param>
/// <param name="HighPrice">The high end of the usual price range, without the dearest trades.</param>
/// <param name="Margin">What a unit bought low and sold high leaves after tax.</param>
public sealed record GetMarketTradesResponse(
    Id<Symbol> SymbolId,
    string SymbolName,
    string? SymbolSubcode,
    decimal TotalSpent,
    decimal LowPrice,
    decimal HighPrice,
    decimal TotalVolume,
    int NumTransactions,
    decimal Limit,
    decimal Margin
)
{
    public decimal AveragePrice => TotalSpent / TotalVolume;
    public decimal Roi => Margin / LowPrice;
    public decimal TotalGain => Margin * Math.Min(TotalVolume, Limit);
}
