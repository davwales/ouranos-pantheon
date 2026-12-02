using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Signals;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Signals.Shared;

/// <summary>
///     The one reading of a signal value in [-1, 1], shared by every query that returns signals
///     so the same value is never labelled differently on two pages.
/// </summary>
public static class SignalClassifier
{
    public const decimal StrongThreshold = 0.67m;

    public const decimal MediumThreshold = 0.33m;

    private const int AggregatedScoreDecimals = 2;

    public static SignalDirection Direction(decimal value)
    {
        return value switch
        {
            > 0 => SignalDirection.Bullish,
            < 0 => SignalDirection.Bearish,
            _ => SignalDirection.Neutral,
        };
    }

    public static SignalStrength Strength(decimal value)
    {
        return Math.Abs(value) switch
        {
            >= StrongThreshold => SignalStrength.Strong,
            >= MediumThreshold => SignalStrength.Medium,
            _ => SignalStrength.Weak,
        };
    }

    /// <summary>
    ///     Flip is favourable only when every flip signal is positive, because one bad spread or
    ///     volume reading sinks a flip; merch is favourable when any merch signal is positive.
    /// </summary>
    public static SignalSummary Summarize(
        IReadOnlyCollection<(decimal Value, IReadOnlyList<InvestmentIntent> Intents)> signals
    )
    {
        if (signals.Count == 0)
        {
            return new SignalSummary(0m, 0, 0, 0, false, false);
        }

        var flipValues = signals
            .Where(s => s.Intents.Contains(InvestmentIntent.Flip))
            .Select(s => s.Value)
            .ToList();

        return new SignalSummary(
            Math.Round(signals.Average(s => s.Value), AggregatedScoreDecimals),
            signals.Count(s => s.Value > 0),
            signals.Count(s => s.Value < 0),
            signals.Count(s => s.Value == 0),
            flipValues.Count > 0 && flipValues.All(v => v > 0),
            signals.Any(s => s.Intents.Contains(InvestmentIntent.Merch) && s.Value > 0)
        );
    }
}
