namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

/// <param name="LookbackHours">Recent trades that prices are read from.</param>
/// <param name="ThinLookbackHours">
///     Longer window used for symbols with fewer than <paramref name="MinTrades" /> trades in the
///     normal one.
/// </param>
/// <param name="MinTrades">Fewest trades a symbol needs to be priced.</param>
/// <param name="SellPercentile">
///     Where in the window's volume a patient sell order is priced: at 0.9, a tenth of the volume
///     traded at or above it.
/// </param>
/// <param name="StopLoss">Fall below the unit cost, as a fraction of it, that calls for a cut.</param>
/// <param name="GraceDays">
///     Days a position is held before it can be cut. Most flips that go on to sell at a profit do
///     so within days, so an immediate stop mostly sells ordinary price noise at a loss.
/// </param>
public sealed record ExitOptions(
    int LookbackHours,
    int ThinLookbackHours,
    int MinTrades,
    decimal SellPercentile,
    decimal StopLoss,
    int GraceDays
)
{
    public const string SectionName = "Exits";

    public ExitOptions()
        : this(
            LookbackHours: 48,
            ThinLookbackHours: 7 * 24,
            MinTrades: 8,
            SellPercentile: 0.9m,
            StopLoss: 0.1m,
            GraceDays: 7
        ) { }
}
