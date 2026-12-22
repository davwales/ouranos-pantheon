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

    /// <summary>
    /// Days without trades a symbol may have in its history. Requiring every day would stop all
    /// forecasts for <c>HistoryDays</c> days after one day of ingestion downtime.
    /// </summary>
    private const int MaxMissingDays = 3;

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

        var lastGeneratedAt = await GetLastGeneratedAtAsync(ct);
        WarnIfRunsWereMissed(lastGeneratedAt, targetBase);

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

        // Without this the scheduler reports a healthy job while forecasts silently run out. A
        // market that has never been forecast may simply not have enough history yet.
        if (totalForecasts == 0 && lastGeneratedAt < targetBase)
        {
            throw new InvalidOperationException(
                $"No forecasts were generated for any of {symbols.Count} symbols."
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

    private async Task<DateTimeOffset?> GetLastGeneratedAtAsync(CancellationToken ct)
    {
        return await _dbContext
            .ForecastRuns.AsNoTracking()
            .OrderByDescending(r => r.GeneratedAt)
            .Select(r => (DateTimeOffset?)r.GeneratedAt)
            .FirstOrDefaultAsync(ct);
    }

    private void WarnIfRunsWereMissed(DateTimeOffset? lastGeneratedAt, DateTimeOffset targetBase)
    {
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

        var pointsBySymbol = bucketedTrades
            .GroupBy(b => b.SymbolId)
            .ToDictionary(
                g => g.Key,
                g =>
                    g.ToDictionary(
                        b => b.Bucket.UtcDateTime.Date,
                        b => new ForecastModelPoint(
                            b.AveragePrice,
                            b.MinPrice,
                            b.MaxPrice,
                            b.Volume
                        )
                    )
            );

        var inputs = new List<SymbolForecastInput>(pointsBySymbol.Count);
        foreach (var symbol in symbols)
        {
            if (
                pointsBySymbol.TryGetValue(symbol.Id, out var pointsByDay)
                && TryFillHistory(pointsByDay, since.UtcDateTime.Date, historyDays) is { } history
            )
            {
                inputs.Add(new SymbolForecastInput(symbol, history));
            }
        }

        return inputs;
    }

    /// <summary>
    /// One point per day, repeating the previous day where a day has no trades: the model needs
    /// every day, and a zero volume would read as a collapse in trading. Null when too many days
    /// are missing, or when the last one is, since the forecast starts from its price.
    /// </summary>
    private static List<ForecastModelPoint>? TryFillHistory(
        Dictionary<DateTime, ForecastModelPoint> pointsByDay,
        DateTime firstDay,
        int historyDays
    )
    {
        if (
            pointsByDay.Count < historyDays - MaxMissingDays
            || !pointsByDay.ContainsKey(firstDay.AddDays(historyDays - 1))
        )
        {
            return null;
        }

        var previous = pointsByDay[pointsByDay.Keys.Min()];
        var history = new List<ForecastModelPoint>(historyDays);

        for (var i = 0; i < historyDays; i++)
        {
            previous = pointsByDay.GetValueOrDefault(firstDay.AddDays(i), previous);
            history.Add(previous);
        }

        return history;
    }
}
