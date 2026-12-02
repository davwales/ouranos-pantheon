using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;

namespace Ouranos.Pantheon.Modules.Plutus.Shared.Database.Querying;

public static class ForecastQueries
{
    /// <summary>
    ///     The latest forecast of each symbol, unless every day it predicts has passed. Every read
    ///     of forecasts goes through this, so an old forecast is never served as current.
    /// </summary>
    public static IQueryable<Forecast> WhereCurrentPerSymbol(
        this IQueryable<Forecast> forecasts,
        ForecastingOptions options,
        DateTimeOffset now
    )
    {
        // Day one is the day the forecast was generated, so the last predicted day ends
        // NumPredictions days after generation.
        var horizonStart = now.AddDays(-options.NumPredictions);
        var withinHorizon = forecasts.Where(f => f.CreatedAt > horizonStart);

        return withinHorizon.Where(f =>
            f.CreatedAt
            == withinHorizon
                .Where(f2 => f2.MarketId == f.MarketId && f2.SymbolId == f.SymbolId)
                .Max(f2 => f2.CreatedAt)
        );
    }
}
