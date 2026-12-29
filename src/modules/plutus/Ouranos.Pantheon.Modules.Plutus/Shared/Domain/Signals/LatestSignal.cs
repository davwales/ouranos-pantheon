using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Signals;

public sealed record LatestSignal(Id<Symbol> SymbolId, SignalType SignalType, decimal LastValue)
{
    /// <summary>
    ///     How old a signal can be and still count as current. Mirrors the cutoff in the
    ///     <c>plutus.latest_signals</c> view.
    /// </summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(2);
}
