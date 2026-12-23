using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database.Querying;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Filtering;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Pagination;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Sorting;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast;

public sealed class GetMarketForecastHandler
    : IPantheonHandler<GetMarketForecastInput, PagedResponse<GetMarketForecastResponse>>
{
    private static readonly FilterBuilder<Forecast> FilterBuilder = new FilterBuilder<Forecast>()
        .On(nameof(GetMarketForecastResponse.SymbolId), f => f.SymbolId)
        .On(nameof(GetMarketForecastResponse.SymbolName), f => f.Symbol.Name, caseInsensitive: true)
        .On(
            nameof(GetMarketForecastResponse.SymbolSubcode),
            f => f.Symbol.Subcode,
            caseInsensitive: true
        );

    private const string LatestPriceField =
        $"{nameof(GetMarketForecastResponse.Latest)}.{nameof(ForecastPoint.AveragePrice)}";

    private const string DayOnePriceField =
        $"{nameof(GetMarketForecastResponse.DayOne)}.{nameof(GetMarketForecastPredictionResponse.AveragePrice)}";

    private const string DayTwoPriceField =
        $"{nameof(GetMarketForecastResponse.DayTwo)}.{nameof(GetMarketForecastPredictionResponse.AveragePrice)}";

    private const string DaySevenPriceField =
        $"{nameof(GetMarketForecastResponse.DaySeven)}.{nameof(GetMarketForecastPredictionResponse.AveragePrice)}";

    private const string DayOneGainField =
        $"{nameof(GetMarketForecastResponse.DayOne)}.{nameof(GetMarketForecastPredictionResponse.Gain)}";

    private const string DayOneMarginField =
        $"{nameof(GetMarketForecastResponse.DayOne)}.{nameof(GetMarketForecastPredictionResponse.Margin)}";

    private const string DayTwoMarginField =
        $"{nameof(GetMarketForecastResponse.DayTwo)}.{nameof(GetMarketForecastPredictionResponse.Margin)}";

    private const string DayTwoGainField =
        $"{nameof(GetMarketForecastResponse.DayTwo)}.{nameof(GetMarketForecastPredictionResponse.Gain)}";

    private const string PathMarginField = nameof(GetMarketForecastResponse.PathMargin);

    private const string PathReturnField = nameof(GetMarketForecastResponse.PathReturn);

    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetMarketForecastHandler> _logger;
    private readonly IOptions<QueryOptions> _queryOptions;
    private readonly IOptions<PlutusOptions> _options;

    public GetMarketForecastHandler(
        ILogger<GetMarketForecastHandler> logger,
        PlutusDbContext dbContext,
        IOptions<QueryOptions> queryOptions,
        IOptions<PlutusOptions> options
    )
    {
        Guard.Against.Null(logger);
        Guard.Against.Null(dbContext);
        Guard.Against.Null(queryOptions);
        Guard.Against.Null(options);

        _logger = logger;
        _dbContext = dbContext;
        _queryOptions = queryOptions;
        _options = options;
    }

    public async Task<PagedResponse<GetMarketForecastResponse>> Handle(
        GetMarketForecastInput input,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle get market forecast query '{@query}'.", input);
        cancellationToken.ThrowIfCancellationRequested();

        var limits = _queryOptions.Value;
        Guard.Against.OutOfRange(input.Skip, nameof(input.Skip), 0, limits.MaxSkip);
        Guard.Against.OutOfRange(
            input.Take,
            nameof(input.Take),
            limits.MinPageSize,
            limits.MaxPageSize
        );

        var market = await _dbContext
            .Markets.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == input.MarketId, cancellationToken);

        Guard.Against.NotFound(input.MarketId, market);

        // Mirrors MarketRules.UnitTax inline, because the margins are sorted in SQL and EF cannot
        // translate a call into it.
        var tax = market.Taxes.Flat ?? new FlatTax(0, 0, 0);
        var taxRate = tax.Rate;
        var taxMinimum = tax.Minimum;
        var taxMaximum = tax.Maximum;

        var forecasts = _dbContext
            .Forecasts.AsNoTracking()
            .Where(f => f.MarketId == input.MarketId && f.Predictions.Count >= 7)
            .WhereCurrentPerSymbol(_options.Value.Forecasting, DateTimeOffset.UtcNow)
            .FilterBy(input.Filter, FilterBuilder);

        if (input.MovingOnly)
        {
            var minimumMove = _options.Value.Forecasting.MinimumPathMove;
            forecasts = forecasts.Where(f =>
                Math.Abs(
                    f.Predictions.Skip(6).First().AveragePrice - f.Predictions.First().AveragePrice
                ) >= minimumMove
            );
        }

        var totalCount = await forecasts.CountAsync(cancellationToken);

        var page = await forecasts
            .Select(f => new
            {
                f.Id,
                f.MarketId,
                f.SymbolId,
                SymbolName = f.Symbol.Name,
                SymbolSubcode = f.Symbol.Subcode,
                GeneratedAt = f.CreatedAt,
                f.Latest,
                DayOnePrice = f.Predictions.First().AveragePrice,
                DayTwoPrice = f.Predictions.Skip(1).First().AveragePrice,
                DaySevenPrice = f.Predictions.Skip(6).First().AveragePrice,
                // Buy at day one's price, sell at day seven's: the forecast's tradeable signal, as
                // the latest price has moved on by the time anyone can act on the forecast.
                PathMargin = f.Predictions.Skip(6).First().AveragePrice
                    - (
                        Math.Floor(f.Predictions.Skip(6).First().AveragePrice * taxRate)
                        < taxMinimum
                            ? 0m
                            : Math.Min(
                                Math.Floor(f.Predictions.Skip(6).First().AveragePrice * taxRate),
                                taxMaximum
                            )
                    )
                    - f.Predictions.First().AveragePrice,
                DayOneMargin = f.Predictions.First().AveragePrice
                    - (
                        Math.Floor(f.Predictions.First().AveragePrice * taxRate) < taxMinimum
                            ? 0m
                            : Math.Min(
                                Math.Floor(f.Predictions.First().AveragePrice * taxRate),
                                taxMaximum
                            )
                    )
                    - f.Latest.AveragePrice,
                DayOneGain = (
                    f.Predictions.First().AveragePrice
                    - (
                        Math.Floor(f.Predictions.First().AveragePrice * taxRate) < taxMinimum
                            ? 0m
                            : Math.Min(
                                Math.Floor(f.Predictions.First().AveragePrice * taxRate),
                                taxMaximum
                            )
                    )
                    - f.Latest.AveragePrice
                ) * f.Predictions.First().Volume,
                DayTwoMargin = f.Predictions.Skip(1).First().AveragePrice
                    - (
                        Math.Floor(f.Predictions.Skip(1).First().AveragePrice * taxRate)
                        < taxMinimum
                            ? 0m
                            : Math.Min(
                                Math.Floor(f.Predictions.Skip(1).First().AveragePrice * taxRate),
                                taxMaximum
                            )
                    )
                    - f.Latest.AveragePrice,
                DayTwoGain = (
                    f.Predictions.Skip(1).First().AveragePrice
                    - (
                        Math.Floor(f.Predictions.Skip(1).First().AveragePrice * taxRate)
                        < taxMinimum
                            ? 0m
                            : Math.Min(
                                Math.Floor(f.Predictions.Skip(1).First().AveragePrice * taxRate),
                                taxMaximum
                            )
                    )
                    - f.Latest.AveragePrice
                ) * f.Predictions.Skip(1).First().Volume,
                Predictions = f
                    .Predictions.Select(p => new GetMarketForecastPredictionResponse(
                        p.AveragePrice,
                        p.MinPrice,
                        p.MaxPrice,
                        p.Volume,
                        p.AveragePrice
                            - (
                                Math.Floor(p.AveragePrice * taxRate) < taxMinimum
                                    ? 0m
                                    : Math.Min(Math.Floor(p.AveragePrice * taxRate), taxMaximum)
                            )
                            - f.Latest.AveragePrice,
                        (
                            p.AveragePrice
                            - (
                                Math.Floor(p.AveragePrice * taxRate) < taxMinimum
                                    ? 0m
                                    : Math.Min(Math.Floor(p.AveragePrice * taxRate), taxMaximum)
                            )
                            - f.Latest.AveragePrice
                        ) * p.Volume,
                        p.AveragePrice - f.Latest.AveragePrice,
                        p.MinPrice - f.Latest.MinPrice,
                        p.MaxPrice - f.Latest.MaxPrice,
                        p.Volume - f.Latest.Volume,
                        p.AveragePrice * p.Volume - f.Latest.AveragePrice * f.Latest.Volume
                    ))
                    .ToList(),
            })
            .SortBy(input.SortField, input.SortDirection, builder =>
                builder
                    .On(nameof(GetMarketForecastResponse.SymbolName), x => x.SymbolName)
                    .On(nameof(GetMarketForecastResponse.SymbolSubcode), x => x.SymbolSubcode)
                    .On(nameof(GetMarketForecastResponse.GeneratedAt), x => x.GeneratedAt)
                    .On(LatestPriceField, x => x.Latest.AveragePrice)
                    .On(DayOnePriceField, x => x.DayOnePrice)
                    .On(DayTwoPriceField, x => x.DayTwoPrice)
                    .On(DaySevenPriceField, x => x.DaySevenPrice)
                    .On(DayOneMarginField, x => x.DayOneMargin)
                    .On(DayOneGainField, x => x.DayOneGain)
                    .On(DayTwoMarginField, x => x.DayTwoMargin)
                    .On(DayTwoGainField, x => x.DayTwoGain)
                    .On(PathMarginField, x => x.PathMargin)
                    .On(PathReturnField, x => x.PathMargin / x.DayOnePrice)
                    .Default(x => x.PathMargin / x.DayOnePrice)
                    .ThenBy(x => x.Id)
            )
            .Paginate(input.Skip, input.Take)
            .ToListAsync(cancellationToken);

        var items = page.Select(f => new GetMarketForecastResponse(
                f.Id,
                f.MarketId,
                f.SymbolId,
                f.SymbolName,
                f.SymbolSubcode,
                f.GeneratedAt,
                f.Latest,
                f.Predictions.ElementAt(0),
                f.Predictions.ElementAt(1),
                f.Predictions.ElementAt(2),
                f.Predictions.ElementAt(3),
                f.Predictions.ElementAt(4),
                f.Predictions.ElementAt(5),
                f.Predictions.ElementAt(6),
                f.PathMargin,
                f.PathMargin / f.DayOnePrice
            ))
            .ToList();

        _logger.LogDebug("Successfully handled get market forecast query.");
        return new PagedResponse<GetMarketForecastResponse>(
            items,
            totalCount,
            input.Skip,
            input.Take
        );
    }
}
