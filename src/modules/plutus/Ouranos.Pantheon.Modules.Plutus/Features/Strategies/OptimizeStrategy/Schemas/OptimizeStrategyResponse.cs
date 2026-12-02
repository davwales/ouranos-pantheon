using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Strategies.OptimizeStrategy.Schemas;

/// <param name="BacktestId">The queued optimization run.</param>
/// <param name="RandomSeed">Seed of the search; pass it again to reproduce the run.</param>
public sealed record OptimizeStrategyResponse(Id<Backtest> BacktestId, int RandomSeed);
