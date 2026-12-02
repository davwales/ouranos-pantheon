namespace Ouranos.Pantheon.Modules.Plutus.Features.Assistants.Tools.GetForecast.Schemas;

/// <param name="DayOneDate">The UTC day that day one predicts: the day the forecast was generated.</param>
public sealed record ForecastData(
    DateOnly DayOneDate,
    ForecastPriceData Baseline,
    IReadOnlyList<ForecastDayData> Days,
    ForecastErrorData? Error
);
