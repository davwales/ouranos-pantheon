using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

/// <summary>
///     Decides how to get out of a held position. It is listed near the top of the recent price
///     range and never below break-even, until the market has fallen past the cut price; then it is
///     sold at a price that clears quickly, because waiting for break-even ties up the money in
///     symbols that mostly keep falling.
/// </summary>
public static class ExitPlanner
{
    public static ExitPlan Plan(
        decimal unitCost,
        TimeSpan held,
        RecentPrices? prices,
        MarketRules rules,
        ExitOptions options
    )
    {
        Guard.Against.NegativeOrZero(unitCost);
        Guard.Against.Null(rules);
        Guard.Against.Null(options);

        var cutPrice = unitCost * (1 - options.StopLoss);

        // BreakEvenAsk rounds up to a whole unit, which is too coarse for untaxed markets that
        // trade in fractions.
        var breakEven = rules.Tax is null ? unitCost : rules.BreakEvenAsk(unitCost);

        if (prices is null)
        {
            return new ExitPlan(ExitAction.NoPrice, null, cutPrice, breakEven);
        }

        if (prices.Market < cutPrice && held >= TimeSpan.FromDays(options.GraceDays))
        {
            return new ExitPlan(ExitAction.Cut, prices.Quick, cutPrice, breakEven);
        }

        return prices.Patient >= breakEven
            ? new ExitPlan(ExitAction.Sell, prices.Patient, cutPrice, breakEven)
            : new ExitPlan(ExitAction.Hold, breakEven, cutPrice, breakEven);
    }
}
