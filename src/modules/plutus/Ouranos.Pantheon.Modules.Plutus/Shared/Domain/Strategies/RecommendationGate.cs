namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

/// <summary>A check a symbol must pass to be recommended.</summary>
public enum RecommendationGate
{
    /// <summary>No usable two-sided price: too few paired trades, below the minimum price, or the price moved too far.</summary>
    NoQuote = 1,

    /// <summary>Too little trading to buy, or to fill a meaningful order.</summary>
    Illiquid = 2,

    /// <summary>None of the strategy's weighted inputs has a score.</summary>
    NoSignal = 3,

    /// <summary>Scored at or below the buy threshold.</summary>
    BelowThreshold = 4,

    /// <summary>Margin after tax is below the minimum margin.</summary>
    BelowMargin = 5,

    /// <summary>Passed every check, but better-ranked symbols filled every position or order.</summary>
    MaxPositions = 6,

    /// <summary>The budget left cannot buy a meaningful order.</summary>
    InsufficientBudget = 7,

    /// <summary>The symbol's order limit leaves too small an order.</summary>
    OrderLimit = 8,

    /// <summary>The strategy already has an open position in the symbol.</summary>
    AlreadyHeld = 9,
}
