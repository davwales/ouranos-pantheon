namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;

/// <summary>How much of a run's profit depends on its single most profitable symbol.</summary>
/// <param name="SymbolsTraded">Distinct symbols with a closed position.</param>
/// <param name="TopSymbolName">The most profitable symbol; null when no symbol made a profit.</param>
/// <param name="TopSymbolProfitShare">
///     The top symbol's share of gross profit (the profit of all profitable symbols), 0 to 1;
///     null when no symbol made a profit.
/// </param>
/// <param name="ReturnPercentExcludingTopSymbol">
///     Return on the budget without the top symbol's profit, as a fraction.
/// </param>
/// <param name="IsConcentrated">
///     Whether the top symbol's share exceeds <see cref="MaxSymbolProfitShare" />.
/// </param>
public sealed record BacktestConcentration(
    int SymbolsTraded,
    string? TopSymbolName,
    decimal? TopSymbolProfitShare,
    decimal ReturnPercentExcludingTopSymbol,
    bool IsConcentrated
)
{
    /// <summary>
    ///     The share of gross profit one symbol may contribute before a run counts as
    ///     concentrated. The optimizer discounts profit beyond the same share.
    /// </summary>
    public const decimal MaxSymbolProfitShare = 0.25m;

    /// <summary>Null when there is nothing to measure: no positions or no budget.</summary>
    public static BacktestConcentration? From(
        IReadOnlyCollection<BacktestPosition> positions,
        decimal budget
    )
    {
        if (budget <= 0 || positions.Count == 0)
        {
            return null;
        }

        var bySymbol = ProfitBySymbol(positions);
        var netProfit = bySymbol.Sum(s => s.ProfitLoss);
        var top = bySymbol.MaxBy(s => s.ProfitLoss);

        if (top.ProfitLoss <= 0)
        {
            return new BacktestConcentration(bySymbol.Count, null, null, netProfit / budget, false);
        }

        var share = top.ProfitLoss / bySymbol.Where(s => s.ProfitLoss > 0).Sum(s => s.ProfitLoss);

        return new BacktestConcentration(
            bySymbol.Count,
            top.SymbolName,
            share,
            (netProfit - top.ProfitLoss) / budget,
            share > MaxSymbolProfitShare
        );
    }

    public static IReadOnlyList<(string SymbolName, decimal ProfitLoss)> ProfitBySymbol(
        IReadOnlyCollection<BacktestPosition> positions
    )
    {
        return
        [
            .. positions
                .GroupBy(p => p.SymbolId)
                .Select(g => (g.First().SymbolName, g.Sum(p => p.ProfitLoss))),
        ];
    }
}
