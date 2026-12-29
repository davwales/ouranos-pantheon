using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;

/// <summary>
///     A symbol's trades over one time frame. <see cref="MinPrice" /> and <see cref="MaxPrice" />
///     are single trades, so one mistyped price sets them. Rank and compare symbols by the usual
///     range instead: <see cref="LowPrice" /> to <see cref="HighPrice" />.
/// </summary>
public sealed record MarketTradeSnapshot(
    Id<Market> MarketId,
    Id<Symbol> SymbolId,
    TimeFrame TimeFrame,
    decimal TotalSpent,
    decimal MinPrice,
    decimal MaxPrice,
    decimal TotalVolume,
    int NumTransactions,
    decimal Limit,
    decimal Tax
)
{
    /// <summary>
    ///     The low end of the usual price range, which one trade can't set. Only read from the
    ///     database; snapshots rebuilt for a backtest leave it at zero.
    /// </summary>
    public decimal LowPrice { get; init; }

    /// <summary>The high end of the usual price range. See <see cref="LowPrice" />.</summary>
    public decimal HighPrice { get; init; }

    /// <summary>
    ///     What buying at <see cref="LowPrice" /> and selling at <see cref="HighPrice" /> leaves per
    ///     unit after tax.
    /// </summary>
    public decimal Margin { get; init; }

    /// <summary>
    ///     <see cref="Margin" /> on as many units as one buy limit and the traded volume allow.
    /// </summary>
    public decimal TotalGain => Margin * Math.Min(TotalVolume, Limit);

    /// <summary>
    ///     <see cref="Margin" /> relative to <see cref="LowPrice" />, or null without a price.
    /// </summary>
    public decimal? Roi => LowPrice > 0 ? Margin / LowPrice : null;
}
