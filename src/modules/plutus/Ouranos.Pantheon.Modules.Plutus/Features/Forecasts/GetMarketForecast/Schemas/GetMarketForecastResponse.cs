using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast.Schemas;

/// <param name="GeneratedAt">When the forecast was generated; <c>DayOne</c> is that UTC day.</param>
public sealed record GetMarketForecastResponse(
    Id<Forecast> Id,
    Id<Market> MarketId,
    Id<Symbol> SymbolId,
    string SymbolName,
    string? SymbolSubcode,
    DateTimeOffset GeneratedAt,
    ForecastPoint Latest,
    GetMarketForecastPredictionResponse DayOne,
    GetMarketForecastPredictionResponse DayTwo,
    GetMarketForecastPredictionResponse DayThree,
    GetMarketForecastPredictionResponse DayFour,
    GetMarketForecastPredictionResponse DayFive,
    GetMarketForecastPredictionResponse DaySix,
    GetMarketForecastPredictionResponse DaySeven
);
