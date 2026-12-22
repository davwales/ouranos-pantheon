namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

/// <summary>What to do with a held position. Declared in the order they need attention.</summary>
public enum ExitAction
{
    /// <summary>The market fell past the cut price and the grace period is over: sell at once.</summary>
    Cut = 0,

    /// <summary>A patient sell order at a price the market has recently paid makes a profit.</summary>
    Sell = 1,

    /// <summary>Under water but not past the cut price: list at break-even and wait.</summary>
    Hold = 2,

    /// <summary>Too few recent trades to price the symbol.</summary>
    NoPrice = 3,
}
