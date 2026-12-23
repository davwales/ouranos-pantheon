using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllStrategies.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Filtering;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Pagination;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Sorting;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllStrategies;

public sealed class GetAllStrategiesHandler
    : IPantheonHandler<GetAllStrategiesInput, PagedResponse<GetAllStrategiesResponse>>
{
    private static readonly FilterBuilder<GetAllStrategiesResponse> FilterBuilder =
        new FilterBuilder<GetAllStrategiesResponse>()
            .On(nameof(GetAllStrategiesResponse.Name), x => x.Name, caseInsensitive: true)
            .On(nameof(GetAllStrategiesResponse.IsActive), x => x.IsActive)
            .On(nameof(GetAllStrategiesResponse.BacktestCount), x => x.BacktestCount)
            .On(nameof(GetAllStrategiesResponse.LastBacktestReturn), x => x.LastBacktestReturn)
            .On(nameof(GetAllStrategiesResponse.LastBacktestWinRate), x => x.LastBacktestWinRate);

    private static readonly SortBuilder<GetAllStrategiesResponse> SortBuilder =
        new SortBuilder<GetAllStrategiesResponse>()
            .On(nameof(GetAllStrategiesResponse.Name), x => x.Name)
            .On(nameof(GetAllStrategiesResponse.BacktestCount), x => x.BacktestCount)
            .On(nameof(GetAllStrategiesResponse.LastBacktestReturn), x => x.LastBacktestReturn)
            .On(nameof(GetAllStrategiesResponse.LastBacktestWinRate), x => x.LastBacktestWinRate)
            .On(nameof(GetAllStrategiesResponse.IsActive), x => x.IsActive)
            .On(nameof(GetAllStrategiesResponse.CreatedAt), x => x.CreatedAt)
            .Default(x => x.CreatedAt)
            .ThenBy(x => x.Id);

    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetAllStrategiesHandler> _logger;
    private readonly IOptions<QueryOptions> _queryOptions;

    public GetAllStrategiesHandler(
        ILogger<GetAllStrategiesHandler> logger,
        PlutusDbContext dbContext,
        IOptions<QueryOptions> queryOptions
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);
        Guard.Against.Null(queryOptions);

        _logger = logger;
        _dbContext = dbContext;
        _queryOptions = queryOptions;
    }

    public async Task<PagedResponse<GetAllStrategiesResponse>> Handle(
        GetAllStrategiesInput input,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get all strategies query '{@query}'.", input);
        cancellationToken.ThrowIfCancellationRequested();

        var limits = _queryOptions.Value;
        Guard.Against.OutOfRange(input.Skip, nameof(input.Skip), 0, limits.MaxSkip);
        Guard.Against.OutOfRange(
            input.Take,
            nameof(input.Take),
            limits.MinPageSize,
            limits.MaxPageSize
        );

        var strategies = await _dbContext
            .Strategies.AsNoTracking()
            .Where(s => s.MarketId == input.MarketId)
            .ToListAsync(cancellationToken);

        var strategyIds = strategies.Select(s => s.Id).ToList();

        var backtestSummaries = await _dbContext
            .Backtests.AsNoTracking()
            .Where(b => strategyIds.Contains(b.StrategyId) && b.Status == BacktestStatus.Completed)
            .GroupBy(b => b.StrategyId)
            .Select(g => new
            {
                StrategyId = g.Key,
                Count = g.Count(),
                LastReturn = g.OrderByDescending(b => b.CreatedAt)
                    .Select(b => b.Results != null ? b.Results.TotalReturnPercent : (decimal?)null)
                    .FirstOrDefault(),
                LastWinRate = g.OrderByDescending(b => b.CreatedAt)
                    .Select(b => b.Results != null ? b.Results.WinRate : (decimal?)null)
                    .FirstOrDefault(),
                LastOutSampleReturn = g.OrderByDescending(b => b.CreatedAt)
                    .Select(b =>
                        b.Results != null && b.Results.OutSampleResults != null
                            ? b.Results.OutSampleResults.TotalReturnPercent
                            : (decimal?)null
                    )
                    .FirstOrDefault(),
                LastOutSampleWinRate = g.OrderByDescending(b => b.CreatedAt)
                    .Select(b =>
                        b.Results != null && b.Results.OutSampleResults != null
                            ? b.Results.OutSampleResults.WinRate
                            : (decimal?)null
                    )
                    .FirstOrDefault(),
                LastBudget = g.OrderByDescending(b => b.CreatedAt)
                    .Select(b => (decimal?)b.Budget)
                    .FirstOrDefault(),
                LastAt = g.Max(b => (DateTimeOffset?)b.CreatedAt),
            })
            .ToDictionaryAsync(x => x.StrategyId, cancellationToken);

        var projected = strategies
            .Select(s =>
            {
                var summary = backtestSummaries.GetValueOrDefault(s.Id);

                // An optimization's own results are in-sample, the figures its search was fitted
                // to; only the held-out ones say how the configuration does on unseen data.
                var isHeldOut = summary?.LastOutSampleReturn is not null;
                return new GetAllStrategiesResponse(
                    s.Id,
                    s.MarketId,
                    s.Name,
                    s.Description,
                    s.IsActive,
                    s.CreatedAt,
                    summary?.Count ?? 0,
                    isHeldOut ? summary?.LastOutSampleReturn : summary?.LastReturn,
                    isHeldOut ? summary?.LastOutSampleWinRate : summary?.LastWinRate,
                    summary?.LastBudget,
                    summary?.LastAt,
                    isHeldOut
                );
            })
            .ToList();

        var filtered = projected.AsQueryable().FilterBy(input.Filter, FilterBuilder);
        var totalCount = filtered.Count();

        var items = filtered
            .SortBy(input.SortField, input.SortDirection, SortBuilder)
            .Paginate(input.Skip, input.Take)
            .ToList();

        _logger.LogDebug("Successfully handled get all strategies request.");
        return new PagedResponse<GetAllStrategiesResponse>(
            items,
            totalCount,
            input.Skip,
            input.Take
        );
    }
}
