using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database.Functions;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator;

public sealed class ForecastGeneratorJob : IScheduledJob
{
    public static string Name => "ForecastGenerator";

    /// <summary>Daily at midnight UTC.</summary>
    public static string CronExpression => "0 0 0 * * ?";

    private readonly ILogger<ForecastGeneratorJob> _logger;
    private readonly PlutusDbContext _dbContext;
    private readonly IForecastModelClient _forecastModelClient;
    private readonly IOptions<PlutusOptions> _options;

    public ForecastGeneratorJob(
        ILogger<ForecastGeneratorJob> logger,
        PlutusDbContext dbContext,
        IForecastModelClient forecastModelClient,
        IOptions<PlutusOptions> options
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);
        Guard.Against.Null(forecastModelClient);
        Guard.Against.Null(options);

        _logger = logger;
        _dbContext = dbContext;
        _forecastModelClient = forecastModelClient;
        _options = options;
    }

    public async Task Execute(CancellationToken ct)
    {
        _logger.LogTrace("Starting forecast generation.");
        ct.ThrowIfCancellationRequested();

        if (!_options.Value.Forecasting.IsEnabled)
        {
            _logger.LogInformation("Forecasting is disabled. Skipping execution.");
            return;
        }

        var generatedAt = DateTimeOffset.UtcNow;
        var targetBase = new DateTimeOffset(generatedAt.UtcDateTime.Date, TimeSpan.Zero);

        var symbols = await LoadSymbolsToForecastAsync(targetBase, ct);
        if (symbols.Count == 0)
        {
            _logger.LogInformation("No symbols to process. Skipping execution.");
            return;
        }

        await WarnIfRunsWereMissedAsync(targetBase, ct);

        var run = ForecastRun.Create(
            DatabaseExtensions.CreateId<ForecastRun>(),
            _options.Value.Forecasting.ModelName,
            generatedAt
        );

        _dbContext.ForecastRuns.Add(run);

        var totalForecasts = 0;
        var failedBatches = 0;

        foreach (var batch in symbols.Batch(_options.Value.Forecasting.BatchSize))
        {
            var batchList = batch.ToList();
            var inputs = await LoadBatchInputsAsync(batchList, targetBase, ct);

            if (inputs.Count == 0)
            {
                continue;
            }

            var predictions = await TryForecastAsync(inputs, ct);
            if (predictions is null)
            {
                failedBatches++;
                continue;
            }

            var forecasts = new List<Forecast>(inputs.Count);
            var records = new List<ForecastRecord>();

            for (var i = 0; i < inputs.Count; i++)
            {
                var input = inputs[i];

                if (predictions[i].Any(p => p.AveragePrice <= 0))
                {
                    _logger.LogWarning(
                        "Skipping forecast for symbol '{symbolId}' because the model returned a non-positive predicted price.",
                        input.Symbol.Id
                    );
                    continue;
                }

                var latestMlPoint = input.HistoricalPoints[^1];

                forecasts.Add(
                    Forecast.Create(
                        DatabaseExtensions.CreateId<Forecast>(),
                        input.Symbol.MarketId,
                        input.Symbol.Id,
                        latest: new ForecastPoint(
                            latestMlPoint.AveragePrice,
                            latestMlPoint.MinPrice,
                            latestMlPoint.MaxPrice,
                            latestMlPoint.Volume
                        ),
                        predictions:
                        [
                            .. predictions[i]
                                .Select(p => new ForecastPoint(
                                    p.AveragePrice,
                                    p.MinPrice,
                                    p.MaxPrice,
                                    p.Volume
                                )),
                        ]
                    )
                );

                for (var h = 0; h < predictions[i].Count; h++)
                {
                    var p = predictions[i][h];
                    records.Add(
                        ForecastRecord.Create(
                            DatabaseExtensions.CreateId<ForecastRecord>(),
                            run.Id,
                            input.Symbol.MarketId,
                            input.Symbol.Id,
                            _options.Value.Forecasting.ModelName,
                            generatedAt,
                            targetBase.AddDays(h),
                            h + 1,
                            new ForecastPoint(p.AveragePrice, p.MinPrice, p.MaxPrice, p.Volume)
                        )
                    );
                }
            }

            _dbContext.Forecasts.AddRange(forecasts);
            _dbContext.ForecastRecords.AddRange(records);
            await _dbContext.SaveChangesAsync(ct);

            totalForecasts += forecasts.Count;
        }

        _logger.LogInformation("Generated {Count} forecasts.", totalForecasts);

        if (failedBatches > 0)
        {
            // Fails the run so the scheduler shows it; running the job again forecasts only the
            // symbols that are still missing today's forecast.
            throw new InvalidOperationException(
                $"{failedBatches} forecast batches failed; {totalForecasts} forecasts were generated."
            );
        }
    }

    /// <summary>One batch's predictions, or null when the model failed for that batch.</summary>
    private async Task<List<List<ForecastModelPoint>>?> TryForecastAsync(
        List<SymbolForecastInput> inputs,
        CancellationToken ct
    )
    {
        try
        {
            var predictions = await _forecastModelClient.ForecastAsync(
                new ForecastModelRequest(
                    _options.Value.Forecasting.NumPredictions,
                    [.. inputs.Select(i => i.HistoricalPoints)],
                    _options.Value.Forecasting.ModelName
                ),
                ct
            );

            if (predictions.Count == inputs.Count)
            {
                return predictions;
            }

            _logger.LogError(
                "Skipping a forecast batch: the model returned {predictionCount} forecasts for {symbolCount} symbols.",
                predictions.Count,
                inputs.Count
            );
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogError(
                ex,
                "Skipping a forecast batch of {symbolCount} symbols: the model request failed.",
                inputs.Count
            );
        }

        return null;
    }

    private async Task WarnIfRunsWereMissedAsync(DateTimeOffset targetBase, CancellationToken ct)
    {
        var lastGeneratedAt = await _dbContext
            .ForecastRuns.AsNoTracking()
            .OrderByDescending(r => r.GeneratedAt)
            .Select(r => (DateTimeOffset?)r.GeneratedAt)
            .FirstOrDefaultAsync(ct);

        if (lastGeneratedAt is not { } last)
        {
            return;
        }

        // The job runs once per UTC day, so the previous run should be yesterday's.
        var missedRuns = (int)(targetBase - last.UtcDateTime.Date).TotalDays - 1;

        if (missedRuns > 0)
        {
            _logger.LogWarning(
                "No forecasts were generated since '{lastGeneratedAt}': {missedRuns} daily runs were missed.",
                last,
                missedRuns
            );
        }
    }

    /// <summary>
    ///     Symbols of forecastable markets that have no forecast from today yet, so a second run on
    ///     the same day adds no duplicates and only fills in what an earlier run left out.
    /// </summary>
    private async Task<List<Symbol>> LoadSymbolsToForecastAsync(
        DateTimeOffset targetBase,
        CancellationToken ct
    )
    {
        var forecastableMarketIds = await _dbContext
            .Markets.AsNoTracking()
            .Where(m => m.IsForecastingEnabled)
            .Select(m => m.Id)
            .ToListAsync(ct);

        if (forecastableMarketIds.Count == 0)
        {
            return [];
        }

        return await _dbContext
            .Symbols.AsNoTracking()
            .Where(s =>
                forecastableMarketIds.Contains(s.MarketId)
                && !_dbContext.Forecasts.Any(f => f.SymbolId == s.Id && f.CreatedAt >= targetBase)
            )
            .ToListAsync(ct);
    }

    private async Task<List<SymbolForecastInput>> LoadBatchInputsAsync(
        List<Symbol> symbols,
        DateTimeOffset targetBase,
        CancellationToken ct
    )
    {
        var historyDays = _options.Value.Forecasting.HistoryDays;
        var since = targetBase.AddDays(-historyDays);
        var symbolIds = symbols.Select(s => s.Id).ToHashSet();

        var bucketedTrades = await _dbContext
            .Trades.AsNoTracking()
            .Where(t =>
                symbolIds.Contains(t.SymbolId) && t.Timestamp >= since && t.Timestamp < targetBase
            )
            .GroupBy(t => new
            {
                t.SymbolId,
                Bucket = TimescaleDbFunctions.TimeBucket(TimeSpan.FromDays(1), t.Timestamp),
            })
            .Select(g => new
            {
                g.Key.SymbolId,
                g.Key.Bucket,
                Volume = g.Sum(t => t.Volume),
                AveragePrice = g.Sum(t => t.Volume) > 0
                    ? g.Sum(t => t.Price * t.Volume) / g.Sum(t => t.Volume)
                    : g.Average(t => t.Price),
                MinPrice = g.Min(t => t.Price),
                MaxPrice = g.Max(t => t.Price),
            })
            .ToListAsync(ct);

        var bucketsBySymbol = bucketedTrades
            .GroupBy(b => b.SymbolId)
            .ToDictionary(g => g.Key, g => g.OrderBy(b => b.Bucket).ToList());

        var symbolDict = symbols.ToDictionary(s => s.Id);

        return
        [
            .. bucketsBySymbol
                .Where(kvp => kvp.Value.Count == historyDays)
                .Select(kvp => new SymbolForecastInput(
                    symbolDict[kvp.Key],
                    [
                        .. kvp.Value.Select(b => new ForecastModelPoint(
                            b.AveragePrice,
                            b.MinPrice,
                            b.MaxPrice,
                            b.Volume
                        )),
                    ]
                )),
        ];
    }
}
