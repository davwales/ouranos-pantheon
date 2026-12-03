namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator.Schemas;

/// <param name="Model">
/// The OuranosMl model to forecast with (<c>Forecasting:ModelName</c>). Sent explicitly so the
/// recorded <c>ForecastRun</c> names the model that served it, not the service's default.
/// </param>
public sealed record ForecastModelRequest(
    int NumPredictions,
    List<List<ForecastModelPoint>> Points,
    string Model
);
