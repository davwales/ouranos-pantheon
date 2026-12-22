using Ardalis.GuardClauses;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

/// <summary>Volume-weighted price levels of a symbol's recent trades.</summary>
/// <param name="Quick">Most of the recent volume traded at or above this, so an order here sells soon.</param>
/// <param name="Market">The median: half of the recent volume traded on each side of it.</param>
/// <param name="Patient">Near the top of what buyers recently paid.</param>
public sealed record RecentPrices(decimal Quick, decimal Market, decimal Patient)
{
    private const decimal QuickPercentile = 0.25m;

    private const decimal MarketPercentile = 0.5m;

    /// <summary>Null when there are too few trades to tell a price from an outlier.</summary>
    public static RecentPrices? From(
        IEnumerable<(decimal Price, decimal Volume)> trades,
        ExitOptions options
    )
    {
        Guard.Against.Null(trades);
        Guard.Against.Null(options);

        var ordered = trades.Where(t => t.Volume > 0).OrderBy(t => t.Price).ToList();
        if (ordered.Count == 0 || ordered.Count < options.MinTrades)
        {
            return null;
        }

        var volume = ordered.Sum(t => t.Volume);

        return new RecentPrices(
            PriceAt(QuickPercentile),
            PriceAt(MarketPercentile),
            PriceAt(options.SellPercentile)
        );

        decimal PriceAt(decimal percentile)
        {
            var target = volume * percentile;
            var traded = 0m;
            foreach (var trade in ordered)
            {
                traded += trade.Volume;
                if (traded >= target)
                {
                    return trade.Price;
                }
            }

            return ordered[^1].Price;
        }
    }
}
