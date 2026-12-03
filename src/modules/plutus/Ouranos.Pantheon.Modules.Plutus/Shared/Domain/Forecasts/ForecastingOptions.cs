namespace Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;

public sealed record ForecastingOptions(
    bool IsEnabled,
    int NumPredictions,
    int HistoryDays,
    int BatchSize,
    string ModelName,
    decimal MinimumPathMove
)
{
    public ForecastingOptions()
        : this(
            IsEnabled: true,
            // The model forecasts at most seven days; OuranosMl rejects more.
            NumPredictions: 7,
            HistoryDays: 30,
            BatchSize: 500,
            ModelName: "plutus-forecasting-v2",
            // Rankings leave out forecasts whose day one to day seven move is smaller than one
            // currency unit: prices trade in whole units, so it cannot be acted on.
            MinimumPathMove: 1m
        ) { }
}
