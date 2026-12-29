using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetForecastEfficacy.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetForecastEfficacy;

public sealed class GetForecastEfficacyHandler
    : IPantheonHandler<GetForecastEfficacyInput, PagedResponse<GetForecastEfficacyResponse>>
{
    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetForecastEfficacyHandler> _logger;
    private readonly IOptions<QueryOptions> _queryOptions;

    public GetForecastEfficacyHandler(
        ILogger<GetForecastEfficacyHandler> logger,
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

    public async Task<PagedResponse<GetForecastEfficacyResponse>> Handle(
        GetForecastEfficacyInput input,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get forecast efficacy query '{@query}'.", input);
        cancellationToken.ThrowIfCancellationRequested();

        var limits = _queryOptions.Value;
        Guard.Against.OutOfRange(input.Skip, nameof(input.Skip), 0, limits.MaxSkip);
        Guard.Against.OutOfRange(
            input.Take,
            nameof(input.Take),
            limits.MinPageSize,
            limits.MaxPageSize
        );

        // Today's trades are still coming in, so a forecast for today can't be scored yet.
        var today = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);

        var groups = FindGroups(input, today);
        var totalCount = await groups.CountAsync(cancellationToken);
        var page = await groups
            .OrderBy(g => g.SymbolId)
            .ThenBy(g => g.ModelName)
            .ThenBy(g => g.HorizonDays)
            .Skip(input.Skip)
            .Take(input.Take)
            .ToListAsync(cancellationToken);

        var items = await ScoreAsync(page, input, today, cancellationToken);

        _logger.LogDebug("Successfully handled get forecast efficacy request.");
        return new PagedResponse<GetForecastEfficacyResponse>(
            items,
            totalCount,
            input.Skip,
            input.Take
        );
    }

    /// <summary>
    ///     Finds the groups from the forecast records alone. Joining the actual prices of a whole
    ///     market first takes minutes, so only the groups on the page are scored. A group whose
    ///     symbol didn't trade on any target day is counted here but has no score.
    /// </summary>
    private IQueryable<ForecastEfficacyGroup> FindGroups(
        GetForecastEfficacyInput input,
        DateTimeOffset today
    )
    {
        var records = _dbContext.ForecastRecords.AsNoTracking().Where(r => r.TargetAt < today);

        if (input.SymbolId is not null)
        {
            records = records.Where(r => r.SymbolId == (Id<Symbol>)input.SymbolId);
        }

        if (input.MarketId is not null)
        {
            records = records.Where(r => r.MarketId == (Id<Market>)input.MarketId);
        }

        if (input.ModelName is not null)
        {
            records = records.Where(r => r.ModelName == input.ModelName);
        }

        if (input.HorizonDays is not null)
        {
            records = records.Where(r => r.HorizonDays == input.HorizonDays);
        }

        if (input.Since is not null)
        {
            records = records.Where(r => r.GeneratedAt >= input.Since);
        }

        if (input.Until is not null)
        {
            records = records.Where(r => r.GeneratedAt <= input.Until);
        }

        return records
            .Select(r => new ForecastEfficacyGroup
            {
                SymbolId = r.SymbolId,
                ModelName = r.ModelName,
                HorizonDays = r.HorizonDays,
            })
            .Distinct();
    }

    private async Task<List<GetForecastEfficacyResponse>> ScoreAsync(
        List<ForecastEfficacyGroup> groups,
        GetForecastEfficacyInput input,
        DateTimeOffset today,
        CancellationToken cancellationToken
    )
    {
        if (groups.Count == 0)
        {
            return [];
        }

        var symbolIds = groups.Select(g => g.SymbolId).Distinct().ToList();

        var evaluated = _dbContext
            .ForecastRecordsWithActuals.AsNoTracking()
            .Where(r =>
                symbolIds.Contains(r.SymbolId)
                && r.TargetAt < today
                && r.ActualAveragePrice != null
                && r.ActualAveragePrice != 0
            );

        if (input.Since is not null)
        {
            evaluated = evaluated.Where(r => r.GeneratedAt >= input.Since);
        }

        if (input.Until is not null)
        {
            evaluated = evaluated.Where(r => r.GeneratedAt <= input.Until);
        }

        var projected =
            from r in evaluated
            join s in _dbContext.Symbols on r.SymbolId equals s.Id
            select new
            {
                r.SymbolId,
                SymbolName = s.Name,
                r.MarketId,
                r.ModelName,
                r.HorizonDays,
                r.GeneratedAt,
                PredictedAvg = r.PredictedAveragePrice,
                ActualAvg = r.ActualAveragePrice ?? 0m,
            };

        var scores = await projected
            .GroupBy(r => new
            {
                r.SymbolId,
                r.SymbolName,
                r.MarketId,
                r.ModelName,
                r.HorizonDays,
            })
            .Select(g => new GetForecastEfficacyResponse(
                g.Key.SymbolId,
                g.Key.SymbolName,
                g.Key.MarketId,
                g.Key.ModelName,
                g.Key.HorizonDays,
                g.Count(),
                g.Average(r => Math.Abs(r.PredictedAvg - r.ActualAvg)),
                g.Average(r =>
                    r.ActualAvg == 0 ? 0 : Math.Abs(r.PredictedAvg - r.ActualAvg) / r.ActualAvg
                ),
                g.Average(r => r.PredictedAvg - r.ActualAvg),
                g.Min(r => r.GeneratedAt),
                g.Max(r => r.GeneratedAt)
            ))
            .ToListAsync(cancellationToken);

        var scoresByGroup = scores.ToDictionary(s => new ForecastEfficacyGroup
        {
            SymbolId = s.SymbolId,
            ModelName = s.ModelName,
            HorizonDays = s.HorizonDays,
        });

        return [.. groups.Where(scoresByGroup.ContainsKey).Select(group => scoresByGroup[group])];
    }
}
