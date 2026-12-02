using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetBacktest.Schemas;

public sealed record GetBacktestResponse(
    Id<Backtest> Id,
    Id<Strategy> StrategyId,
    Id<Market> MarketId,
    DateTimeOffset StartDate,
    DateTimeOffset EndDate,
    decimal Budget,
    BacktestKind Kind,
    BacktestStatus Status,
    int ProgressPercent,
    string? ProgressMessage,
    BacktestResults? Results,
    BacktestConcentration? Concentration,
    List<BacktestPosition> Positions,
    string? ErrorMessage,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int? RandomSeed = null
);
