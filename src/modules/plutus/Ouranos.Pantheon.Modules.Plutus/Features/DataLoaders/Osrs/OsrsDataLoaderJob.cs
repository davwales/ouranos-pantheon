using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs.Models;
using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.DataLoaders;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Scheduling;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Utilities;

namespace Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Osrs;

public sealed class OsrsDataLoaderJob : IScheduledJob
{
    public static string Name => nameof(OsrsDataLoaderJob);

    /// <summary>
    /// Half a minute after each interval ends, because the Wiki takes some seconds to publish it.
    /// </summary>
    public static string CronExpression => "30 0/5 * * * ?";

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    /// <summary>Older trades are compressed, which makes inserting them slow.</summary>
    private static readonly TimeSpan MaxBackfill = TimeSpan.FromDays(7);

    /// <summary>
    /// Three hours. The consumer keeps up with this between runs, so a long backfill does not hold
    /// up current trades, which share its queue.
    /// </summary>
    private const int MaxMissedIntervalsPerRun = 36;

    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(45),
    ];

    private const string PayToPlaySubcode = "p2p";
    private const string FreeToPlaySubcode = "f2p";

    private readonly ILogger<OsrsDataLoaderJob> _logger;
    private readonly IWikiClient _wikiClient;
    private readonly IQueueTradeMessages _queueTradeMessages;
    private readonly IDbContextFactory<PlutusDbContext> _dbContextFactory;
    private readonly IOptions<OsrsDataLoaderOptions> _options;

    public OsrsDataLoaderJob(
        ILogger<OsrsDataLoaderJob> logger,
        IWikiClient wikiClient,
        IQueueTradeMessages queueTradeMessages,
        IDbContextFactory<PlutusDbContext> dbContextFactory,
        IOptions<OsrsDataLoaderOptions> options
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(wikiClient);
        Guard.Against.Null(queueTradeMessages);
        Guard.Against.Null(dbContextFactory);
        Guard.Against.Null(options);

        _logger = logger;
        _wikiClient = wikiClient;
        _queueTradeMessages = queueTradeMessages;
        _dbContextFactory = dbContextFactory;
        _options = options;
    }

    public async Task Execute(CancellationToken cancellationToken)
    {
        _logger.LogTrace("Starting OSRS price load.");
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.Value.IsEnabled)
        {
            return;
        }

        await Retry.ExecuteAsync(LoadNewPrices, RetryDelays, _logger, cancellationToken);

        _logger.LogDebug("OSRS price load completed.");
    }

    private async Task LoadNewPrices(CancellationToken ct)
    {
        var lastProcessed = await LoadLastProcessed(ct);
        var latestPrices = await _wikiClient.GetPrices(cancellationToken: ct);
        var latest = DateTimeOffset.FromUnixTimeSeconds(latestPrices.Timestamp);

        if (latest <= lastProcessed)
        {
            _logger.LogDebug("No new OSRS prices since {Timestamp}.", lastProcessed);
            return;
        }

        var mappings = await _wikiClient.GetMappings(ct);

        // Newest first, so that current prices are loaded even when the backfill fails.
        await PublishTrades(latest, mappings, latestPrices, ct);

        var missed = GetMissedIntervals(lastProcessed, latest).ToList();
        foreach (var timestamp in missed.Take(MaxMissedIntervalsPerRun))
        {
            var prices = await _wikiClient.GetPrices(timestamp, ct);
            await PublishTrades(timestamp, mappings, prices, ct);
            await SaveLastProcessed(timestamp, ct);
        }

        if (missed.Count <= MaxMissedIntervalsPerRun)
        {
            await SaveLastProcessed(latest, ct);
        }
    }

    private static IEnumerable<DateTimeOffset> GetMissedIntervals(
        DateTimeOffset? lastProcessed,
        DateTimeOffset latest
    )
    {
        if (lastProcessed is not { } last)
        {
            yield break;
        }

        var oldest = latest - MaxBackfill;
        var first = last + Interval;

        for (var start = first > oldest ? first : oldest; start < latest; start += Interval)
        {
            yield return start;
        }
    }

    private async Task<DateTimeOffset?> LoadLastProcessed(CancellationToken ct)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
        var state = await db.OsrsDataLoaderStates.FindAsync([OsrsDataLoaderState.SingletonId], ct);
        return state?.LastProcessed;
    }

    private async Task SaveLastProcessed(DateTimeOffset timestamp, CancellationToken ct)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
        var state = await db.OsrsDataLoaderStates.FindAsync([OsrsDataLoaderState.SingletonId], ct);
        Guard.Against.Null(state);
        state.LastProcessed = timestamp;
        await db.SaveChangesAsync(ct);
    }

    private async Task PublishTrades(
        DateTimeOffset timestamp,
        List<Mapping> mappings,
        PriceResponse prices,
        CancellationToken ct
    )
    {
        var messages = MapTrades(timestamp, mappings, prices.Data);
        await _queueTradeMessages.QueueMessages(messages, ct);
        _logger.LogInformation(
            "Processed {Count} OSRS trades for {Timestamp}.",
            messages.Count,
            timestamp
        );
    }

    private List<TradeMessage> MapTrades(
        DateTimeOffset timestamp,
        List<Mapping> mappings,
        Dictionary<string, Price> prices
    )
    {
        List<TradeMessage> trades = [];
        var mappingLookup = mappings.ToDictionary(m => m.Id.ToString(), m => m);

        foreach (var (code, price) in prices)
        {
            if (!mappingLookup.TryGetValue(code, out var mapping))
            {
                _logger.LogWarning("Found price for item '{ItemCode}' with no mapping.", code);
                continue;
            }

            var subcode = mapping.IsMembers ? PayToPlaySubcode : FreeToPlaySubcode;
            var additionalFields = new AdditionalFields(
                mapping.Limit,
                mapping.HighAlch,
                mapping.LowAlch
            );

            if (price is { LowPriceVolume: > 0, AvgLowPrice: not null })
            {
                trades.Add(
                    new TradeMessage(
                        CreateTradeId(code, "low", timestamp),
                        Producer.Osrs,
                        mapping.Id.ToString(),
                        subcode,
                        mapping.Name,
                        price.AvgLowPrice ?? 0,
                        price.LowPriceVolume,
                        timestamp,
                        additionalFields
                    )
                );
            }

            if (price is { HighPriceVolume: > 0, AvgHighPrice: not null })
            {
                trades.Add(
                    new TradeMessage(
                        CreateTradeId(code, "high", timestamp),
                        Producer.Osrs,
                        mapping.Id.ToString(),
                        subcode,
                        mapping.Name,
                        price.AvgHighPrice ?? 0,
                        price.HighPriceVolume,
                        timestamp,
                        additionalFields
                    )
                );
            }
        }

        return trades;
    }

    private static Id<Trade> CreateTradeId(string code, string side, DateTimeOffset timestamp)
    {
        return TradeIds.FromKey($"{code}|{side}|{timestamp.ToUnixTimeSeconds()}");
    }
}
