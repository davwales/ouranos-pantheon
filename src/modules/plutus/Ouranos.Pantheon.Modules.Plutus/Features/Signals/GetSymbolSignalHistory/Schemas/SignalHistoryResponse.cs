using Ouranos.Pantheon.Modules.Plutus.Features.Signals.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Signals;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Signals.GetSymbolSignalHistory.Schemas;

/// <param name="CurrentValue">
/// The value at the end of the requested window, or null when the last one was computed too long
/// before it to count as current. Direction and strength are null with it.
/// </param>
public sealed record SignalHistoryResponse(
    string Type,
    string Label,
    string Description,
    IReadOnlyList<InvestmentIntent> Intents,
    decimal? CurrentValue,
    SignalDirection? Direction,
    SignalStrength? Strength,
    IReadOnlyList<SignalHistoryPoint> History
);
