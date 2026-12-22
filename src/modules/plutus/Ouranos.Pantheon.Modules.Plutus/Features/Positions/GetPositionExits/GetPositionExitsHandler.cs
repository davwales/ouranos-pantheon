using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits;

public sealed class GetPositionExitsHandler
    : IPantheonHandler<GetPositionExitsInput, GetPositionExitsResponse>
{
    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetPositionExitsHandler> _logger;
    private readonly IOptions<ExitOptions> _options;

    public GetPositionExitsHandler(
        ILogger<GetPositionExitsHandler> logger,
        PlutusDbContext dbContext,
        IOptions<ExitOptions> options
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);
        Guard.Against.Null(options);

        _logger = logger;
        _dbContext = dbContext;
        _options = options;
    }

    public async Task<GetPositionExitsResponse> Handle(
        GetPositionExitsInput query,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get position exits query '{@query}'.", query);
        cancellationToken.ThrowIfCancellationRequested();

        var options = _options.Value;
        var now = DateTimeOffset.UtcNow;

        var market = await _dbContext
            .Markets.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == query.MarketId, cancellationToken);
        Guard.Against.NotFound(query.MarketId, market);

        var held = await _dbContext
            .Positions.AsNoTracking()
            .Where(p =>
                p.MarketId == query.MarketId
                && p.Side == PositionSide.Buy
                && p.Status == PositionStatus.Bought
            )
            .Select(p => new
            {
                p.Id,
                p.SymbolId,
                SymbolName = p.Symbol.Name,
                SymbolSubcode = p.Symbol.Subcode,
                p.StrategyId,
                p.Cost,
                p.CreatedAt,
                Quantity = p.Quantity
                    - _dbContext
                        .Positions.Where(s =>
                            s.LinkedBuyPositionId == p.Id && s.Status == PositionStatus.Sold
                        )
                        .Sum(s => s.Quantity),
            })
            .Where(p => p.Quantity > 0)
            .ToListAsync(cancellationToken);

        var pendingSells = await _dbContext
            .Positions.AsNoTracking()
            .Where(p =>
                p.MarketId == query.MarketId
                && p.Side == PositionSide.Sell
                && p.Status == PositionStatus.Pending
                && p.LinkedBuyPositionId != null
            )
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);
        var listings = pendingSells.ToLookup(p => p.LinkedBuyPositionId);

        var prices = await LoadPricesAsync(
            [.. held.Select(p => p.SymbolId).Distinct()],
            now,
            options,
            cancellationToken
        );
        var rules = MarketRules.For(market);

        var exits = held.Select(p =>
            {
                var recent = prices.GetValueOrDefault(p.SymbolId);
                var plan = ExitPlanner.Plan(p.Cost, now - p.CreatedAt, recent, rules, options);

                var profit = recent is null
                    ? (decimal?)null
                    : rules.NetSale(recent.Market, p.Quantity) - (p.Cost * p.Quantity);

                var listed = listings[p.Id].ToList();
                var newest = listed.FirstOrDefault();

                return new PositionExit(
                    p.Id,
                    p.SymbolId,
                    p.SymbolName,
                    p.SymbolSubcode,
                    p.StrategyId,
                    p.Cost,
                    p.Quantity,
                    p.CreatedAt,
                    plan.Action,
                    plan.SellPrice,
                    plan.CutPrice,
                    plan.BreakEvenPrice,
                    recent?.Market,
                    profit,
                    profit / (p.Cost * p.Quantity),
                    newest?.Id,
                    newest?.Cost,
                    listed.Sum(s => s.Quantity)
                );
            })
            .OrderBy(e => e.Action)
            .ThenByDescending(e => Math.Abs(e.UnrealizedProfit ?? 0m))
            .ToList();

        _logger.LogDebug(
            "Successfully handled get position exits request. {count} held positions.",
            exits.Count
        );
        return new GetPositionExitsResponse(exits, options.StopLoss, options.GraceDays);
    }

    /// <summary>Symbols too thinly traded for the normal window are priced from the longer one.</summary>
    private async Task<Dictionary<Id<Symbol>, RecentPrices>> LoadPricesAsync(
        IReadOnlyList<Id<Symbol>> symbolIds,
        DateTimeOffset now,
        ExitOptions options,
        CancellationToken cancellationToken
    )
    {
        var prices = await PricesSinceAsync(
            symbolIds,
            now.AddHours(-options.LookbackHours),
            options,
            cancellationToken
        );

        var thin = symbolIds.Where(id => !prices.ContainsKey(id)).ToList();
        var thinPrices = await PricesSinceAsync(
            thin,
            now.AddHours(-options.ThinLookbackHours),
            options,
            cancellationToken
        );

        foreach (var (symbolId, recent) in thinPrices)
        {
            prices[symbolId] = recent;
        }

        return prices;
    }

    private async Task<Dictionary<Id<Symbol>, RecentPrices>> PricesSinceAsync(
        IReadOnlyList<Id<Symbol>> symbolIds,
        DateTimeOffset since,
        ExitOptions options,
        CancellationToken cancellationToken
    )
    {
        var prices = new Dictionary<Id<Symbol>, RecentPrices>();
        if (symbolIds.Count == 0)
        {
            return prices;
        }

        var trades = await _dbContext
            .Trades.AsNoTracking()
            .Where(t => symbolIds.Contains(t.SymbolId) && t.Timestamp >= since)
            .Select(t => new
            {
                t.SymbolId,
                t.Price,
                t.Volume,
            })
            .ToListAsync(cancellationToken);

        foreach (var symbolTrades in trades.GroupBy(t => t.SymbolId))
        {
            if (
                RecentPrices.From(symbolTrades.Select(t => (t.Price, t.Volume)), options) is
                { } recent
            )
            {
                prices[symbolTrades.Key] = recent;
            }
        }

        return prices;
    }
}
