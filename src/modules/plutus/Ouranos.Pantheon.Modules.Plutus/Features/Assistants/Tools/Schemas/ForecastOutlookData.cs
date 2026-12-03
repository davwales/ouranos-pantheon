namespace Ouranos.Pantheon.Modules.Plutus.Features.Assistants.Tools.Schemas;

/// <param name="DayOneDate">The UTC day that day one predicts: the day the forecast was generated.</param>
/// <param name="CurrentAveragePrice">The latest observed average price the forecast was generated from.</param>
/// <param name="DayOneAveragePrice">The predicted average price on day one.</param>
/// <param name="DayOneGainAfterTax">The predicted after-tax gain from the current price to day one.</param>
/// <param name="DaySevenAveragePrice">The predicted average price on day seven.</param>
/// <param name="DaySevenGainAfterTax">The predicted after-tax gain from the current price to day seven.</param>
/// <param name="DayOneToSevenReturnPercent">
///     The predicted after-tax return, in percent, from buying at day one's price and selling at day seven's.
/// </param>
public sealed record ForecastOutlookData(
    DateOnly DayOneDate,
    decimal CurrentAveragePrice,
    decimal DayOneAveragePrice,
    decimal DayOneGainAfterTax,
    decimal DaySevenAveragePrice,
    decimal DaySevenGainAfterTax,
    decimal DayOneToSevenReturnPercent
);
