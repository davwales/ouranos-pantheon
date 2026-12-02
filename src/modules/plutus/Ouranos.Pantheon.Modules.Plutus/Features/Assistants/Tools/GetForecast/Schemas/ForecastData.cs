namespace Ouranos.Pantheon.Modules.Plutus.Features.Assistants.Tools.GetForecast.Schemas;

/// <param name="DayOneDate">The UTC day that day one predicts: the day the forecast was generated.</param>
/// <param name="Baseline">The latest observed prices and volume the forecast was generated from.</param>
/// <param name="Days">The predictions for each forecast day, starting at day one.</param>
/// <param name="Error">The model's recent forecast error, or <c>null</c> when none has been evaluated.</param>
public sealed record ForecastData(
    DateOnly DayOneDate,
    ForecastPriceData Baseline,
    IReadOnlyList<ForecastDayData> Days,
    ForecastErrorData? Error
);
