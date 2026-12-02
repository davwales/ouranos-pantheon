namespace Ouranos.Pantheon.Modules.Plutus.Features.Assistants.Tools.Schemas;

/// <param name="DayOneDate">The UTC day that day one predicts: the day the forecast was generated.</param>
public sealed record ForecastOutlookData(
    DateOnly DayOneDate,
    decimal CurrentAveragePrice,
    decimal DayOneAveragePrice,
    decimal DayOneGainAfterTax,
    decimal DaySevenAveragePrice,
    decimal DaySevenGainAfterTax
);
