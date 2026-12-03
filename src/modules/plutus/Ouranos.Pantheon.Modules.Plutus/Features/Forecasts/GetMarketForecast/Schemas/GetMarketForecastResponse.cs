using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast.Schemas;

/// <param name="Id">The forecast's identifier.</param>
/// <param name="MarketId">The market the symbol trades in.</param>
/// <param name="SymbolId">The forecast symbol's identifier.</param>
/// <param name="SymbolName">The forecast symbol's display name.</param>
/// <param name="SymbolSubcode">The symbol's subcode, if it has one.</param>
/// <param name="GeneratedAt">When the forecast was generated; <c>DayOne</c> is that UTC day.</param>
/// <param name="Latest">The latest observed prices and volume the forecast was generated from.</param>
/// <param name="DayOne">The prediction for day one.</param>
/// <param name="DayTwo">The prediction for day two.</param>
/// <param name="DayThree">The prediction for day three.</param>
/// <param name="DayFour">The prediction for day four.</param>
/// <param name="DayFive">The prediction for day five.</param>
/// <param name="DaySix">The prediction for day six.</param>
/// <param name="DaySeven">The prediction for day seven.</param>
/// <param name="PathMargin">
///     The after-tax profit per unit from buying at day one's predicted price and selling at day
///     seven's. Unlike the daily margins, it does not start from the latest price, which is gone by
///     the time the forecast can be acted on.
/// </param>
/// <param name="PathReturn">The path margin as a fraction of day one's price; the default ranking.</param>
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
    GetMarketForecastPredictionResponse DaySeven,
    decimal PathMargin,
    decimal PathReturn
);
