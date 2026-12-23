using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.GetMarketForecast.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Forecasts.GetMarketForecast;

public sealed class GetMarketForecastHandlerTests
{
    private readonly IFixture _fixture = new Fixture();
    private readonly GetMarketForecastHandler _handler;
    private readonly PlutusDbContext _dbContext;
    private readonly ILogger<GetMarketForecastHandler> _logger = Substitute.For<
        ILogger<GetMarketForecastHandler>
    >();

    public GetMarketForecastHandlerTests()
    {
        _fixture.Customize(new IdCustomization());

        _dbContext = DbContextExtensions.Mock<PlutusDbContext>();
        _handler = new GetMarketForecastHandler(
            _logger,
            _dbContext,
            Options.Create(new QueryOptions()),
            Options.Create(new PlutusOptions())
        );
    }

    [Fact]
    public async Task Handle_WhenSkipExceedsMax_ShouldThrow()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        var query = new GetMarketForecastInput(market.Id, Skip: 99999, Take: 10);

        // Act
        var get = async () => await _handler.Handle(query, CancellationToken.None);

        // Assert
        await get.ShouldThrowAsync<Exception>();
    }

    [Fact]
    public async Task Handle_WhenTakeExceedsMax_ShouldThrow()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        var query = new GetMarketForecastInput(market.Id, Take: 9999);

        // Act
        var get = async () => await _handler.Handle(query, CancellationToken.None);

        // Assert
        await get.ShouldThrowAsync<Exception>();
    }

    [Fact]
    public async Task Handle_WhenMarketNotFound_ShouldThrowNotFoundException()
    {
        // Arrange
        var query = new GetMarketForecastInput(new Id<Market>(_fixture.Create<string>()), Take: 10);

        // Act
        var get = async () => await _handler.Handle(query, CancellationToken.None);

        // Assert
        await get.ShouldThrowAsync<Exception>();
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var query = new GetMarketForecastInput(new Id<Market>(_fixture.Create<string>()), Take: 10);
        var cancellationToken = new CancellationToken(true);

        // Act
        var get = async () => await _handler.Handle(query, cancellationToken);

        // Assert
        await get.ShouldThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void GetMarketForecastInput_AllProperties_ShouldBeAccessible()
    {
        // Arrange
        var marketId = new Id<Market>(Guid.NewGuid().ToString());
        var input = new GetMarketForecastInput(marketId, "price", "asc", 0, 5, ["Name:eq:Gold"]);

        // Assert
        input.MarketId.ShouldBe(marketId);
        input.SortField.ShouldBe("price");
        input.SortDirection.ShouldBe("asc");
        input.Skip.ShouldBe(0);
        input.Take.ShouldBe(5);
        input.Filter.ShouldNotBeNull();
        input.MovingOnly.ShouldBeFalse();
    }

    [Fact]
    public void GetMarketForecastPredictionResponse_AllProperties_ShouldBeAccessible()
    {
        // Act
        var prediction = new GetMarketForecastPredictionResponse(
            AveragePrice: 100m,
            MinPrice: 90m,
            MaxPrice: 110m,
            Volume: 500m,
            Margin: 20m,
            Gain: 10000m,
            AveragePriceDelta: 5m,
            MinPriceDelta: 2m,
            MaxPriceDelta: 8m,
            VolumeDelta: 50m,
            GainDelta: 1000m
        );

        // Assert
        prediction.AveragePrice.ShouldBe(100m);
        prediction.MinPrice.ShouldBe(90m);
        prediction.MaxPrice.ShouldBe(110m);
        prediction.Volume.ShouldBe(500m);
        prediction.Margin.ShouldBe(20m);
        prediction.Gain.ShouldBe(10000m);
        prediction.AveragePriceDelta.ShouldBe(5m);
        prediction.MinPriceDelta.ShouldBe(2m);
        prediction.MaxPriceDelta.ShouldBe(8m);
        prediction.VolumeDelta.ShouldBe(50m);
        prediction.GainDelta.ShouldBe(1000m);
    }

    [Fact]
    public void GetMarketForecastResponse_AllProperties_ShouldBeAccessible()
    {
        // Arrange
        var prediction = new GetMarketForecastPredictionResponse(
            100m,
            90m,
            110m,
            500m,
            20m,
            10000m,
            5m,
            2m,
            8m,
            50m,
            1000m
        );
        var forecastId = new Id<Forecast>(Guid.NewGuid().ToString());
        var marketId = new Id<Market>(Guid.NewGuid().ToString());
        var symbolId = new Id<Symbol>(Guid.NewGuid().ToString());
        var latest = new ForecastPoint(100m, 90m, 110m, 500m);

        // Act
        var response = new GetMarketForecastResponse(
            forecastId,
            marketId,
            symbolId,
            "Gold",
            null,
            DateTimeOffset.UnixEpoch,
            latest,
            prediction,
            prediction,
            prediction,
            prediction,
            prediction,
            prediction,
            prediction,
            PathMargin: 3m,
            PathReturn: 0.03m
        );

        // Assert
        response.Id.ShouldBe(forecastId);
        response.MarketId.ShouldBe(marketId);
        response.SymbolId.ShouldBe(symbolId);
        response.SymbolName.ShouldBe("Gold");
        response.Latest.ShouldNotBeNull();
        response.DayOne.ShouldNotBeNull();
        response.DayTwo.ShouldNotBeNull();
        response.DayThree.ShouldNotBeNull();
        response.DayFour.ShouldNotBeNull();
        response.DayFive.ShouldNotBeNull();
        response.DaySix.ShouldNotBeNull();
        response.DaySeven.ShouldNotBeNull();
        response.PathMargin.ShouldBe(3m);
        response.PathReturn.ShouldBe(0.03m);
    }

    [Fact]
    public async Task Handle_WhenMultipleForecastsForSameSymbol_ShouldReturnOnlyLatest()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );

        var symbol = Symbol.Create(
            new Id<Symbol>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            null,
            _fixture.Create<string>(),
            market.Id,
            new AdditionalFields()
        );

        var baseTime = DateTimeOffset.UtcNow;
        static List<ForecastPoint> MakePredictions() =>
            [.. Enumerable.Range(0, 7).Select(_ => new ForecastPoint(105m, 95m, 115m, 520m))];

        var olderForecast = Forecast
            .Create(
                new Id<Forecast>(Guid.NewGuid().ToString()),
                market.Id,
                symbol.Id,
                new ForecastPoint(100m, 90m, 110m, 500m),
                MakePredictions()
            )
            .WithCreatedAt(baseTime.AddDays(-5));

        var latestForecast = Forecast
            .Create(
                new Id<Forecast>(Guid.NewGuid().ToString()),
                market.Id,
                symbol.Id,
                new ForecastPoint(102m, 92m, 112m, 510m),
                MakePredictions()
            )
            .WithCreatedAt(baseTime);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(olderForecast);
        await _dbContext.SeedData(latestForecast);

        var query = new GetMarketForecastInput(market.Id, Take: 10);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().Id.ShouldBe(latestForecast.Id);
    }

    [Fact]
    public async Task Handle_WhenLatestForecastIsPastItsHorizon_ShouldNotReturnIt()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        var generatedAt = DateTimeOffset.UtcNow.AddDays(-3);
        var current = await SeedForecast(market.Id, "Gold", 105m, generatedAt: generatedAt);
        await SeedForecast(
            market.Id,
            "Silver",
            110m,
            generatedAt: DateTimeOffset.UtcNow.AddDays(-8)
        );

        var query = new GetMarketForecastInput(
            market.Id,
            SortField: "GeneratedAt",
            SortDirection: "desc",
            Take: 10
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.TotalCount.ShouldBe(1);
        var item = result.Items.Single();
        item.Id.ShouldBe(current.Id);
        item.GeneratedAt.ShouldBe(generatedAt);
    }

    [Fact]
    public async Task Handle_WhenSortByDayOneGainAsc_ShouldReturnItemsOrderedByGain()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        var lowGainForecast = await SeedForecast(market.Id, "Gold", 105m);
        var highGainForecast = await SeedForecast(market.Id, "Silver", 110m);

        var query = new GetMarketForecastInput(
            market.Id,
            SortField: "DayOne.Gain",
            SortDirection: "asc",
            Take: 10
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.TotalCount.ShouldBe(2);
        var items = result.Items.ToList();
        items[0].SymbolId.ShouldBe(lowGainForecast.SymbolId);
        items[0].DayOne.Margin.ShouldBe(5m);
        items[0].DayOne.Gain.ShouldBe(2000m);
        items[1].SymbolId.ShouldBe(highGainForecast.SymbolId);
        items[1].DayOne.Gain.ShouldBe(4000m);
    }

    [Theory]
    [InlineData(1000, 900)]
    [InlineData(1025.5, 1000)]
    [InlineData(40, 30)]
    [InlineData(300000000, 290000000)]
    public async Task Handle_WhenMarketIsTaxed_ShouldSubtractTheSalesTaxFromMarginsAndGains(
        decimal predictedPrice,
        decimal latestPrice
    )
    {
        // Arrange
        var tax = new FlatTax(Minimum: 1m, Maximum: 5_000_000m, Rate: 0.02m);
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(tax)
        );
        await _dbContext.SeedData(market);
        await SeedForecast(market.Id, "Gold", predictedPrice, latestPrice);

        var expectedMargin =
            predictedPrice - new MarketRules(tax).UnitTax(predictedPrice) - latestPrice;

        // Act
        var result = await _handler.Handle(
            new GetMarketForecastInput(market.Id, Take: 10),
            CancellationToken.None
        );

        // Assert
        var item = result.Items.Single();
        item.DayOne.Margin.ShouldBe(expectedMargin);
        item.DayOne.Gain.ShouldBe(expectedMargin * 400m);
        item.DayTwo.Margin.ShouldBe(expectedMargin);
        item.DayTwo.Gain.ShouldBe(expectedMargin * 400m);
    }

    [Fact]
    public async Task Handle_WhenMarketIsTaxed_ShouldSortByTheTaxedGain()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(new FlatTax(Minimum: 1m, Maximum: 5_000_000m, Rate: 0.02m))
        );
        await _dbContext.SeedData(market);

        // Untaxed, the expensive symbol gains more (40 vs 30 per unit); taxed, it gains less (20 vs 28).
        var expensive = await SeedForecast(market.Id, "Gold", 1040m, latestAveragePrice: 1000m);
        var cheap = await SeedForecast(market.Id, "Silver", 130m, latestAveragePrice: 100m);

        // Act
        var result = await _handler.Handle(
            new GetMarketForecastInput(
                market.Id,
                SortField: "DayOne.Gain",
                SortDirection: "desc",
                Take: 10
            ),
            CancellationToken.None
        );

        // Assert
        result.Items.Select(i => i.SymbolId).ShouldBe([cheap.SymbolId, expensive.SymbolId]);
    }

    [Theory]
    [InlineData(1000, 1100)]
    [InlineData(1000, 900)]
    [InlineData(40, 45)]
    [InlineData(300000000, 310000000)]
    public async Task Handle_WhenMarketIsTaxed_ShouldBuyOnDayOneAndSellAfterTaxOnDaySeven(
        decimal dayOnePrice,
        decimal daySevenPrice
    )
    {
        // Arrange
        var tax = new FlatTax(Minimum: 1m, Maximum: 5_000_000m, Rate: 0.02m);
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(tax)
        );
        await _dbContext.SeedData(market);
        await SeedPaths(market.Id, ("Gold", dayOnePrice, daySevenPrice));

        var expectedMargin =
            daySevenPrice - new MarketRules(tax).UnitTax(daySevenPrice) - dayOnePrice;

        // Act
        var result = await _handler.Handle(
            new GetMarketForecastInput(market.Id, Take: 10),
            CancellationToken.None
        );

        // Assert
        var item = result.Items.Single();
        item.PathMargin.ShouldBe(expectedMargin);
        item.PathReturn.ShouldBe(expectedMargin / dayOnePrice);
    }

    [Fact]
    public async Task Handle_WhenNoSortField_ShouldDefaultToPathReturnDescending()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        // The expensive symbol has the larger path margin (50 vs 20) but the smaller return (5% vs 20%).
        var seeded = await SeedPaths(
            market.Id,
            ("Gold", 1000m, 1050m),
            ("Silver", 100m, 120m),
            ("Iron", 100m, 90m)
        );

        var query = new GetMarketForecastInput(market.Id, Take: 10);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result
            .Items.Select(i => i.SymbolId)
            .ShouldBe([seeded[1].SymbolId, seeded[0].SymbolId, seeded[2].SymbolId]);
    }

    [Fact]
    public async Task Handle_WhenSortByPathMarginDesc_ShouldReturnItemsOrderedByPathMargin()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        var seeded = await SeedPaths(market.Id, ("Gold", 1000m, 1050m), ("Silver", 100m, 120m));

        var query = new GetMarketForecastInput(
            market.Id,
            SortField: "PathMargin",
            SortDirection: "desc",
            Take: 10
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.Select(i => i.SymbolId).ShouldBe([seeded[0].SymbolId, seeded[1].SymbolId]);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public async Task Handle_WhenMovingOnly_ShouldLeaveOutPathsMovingLessThanTheMinimum(
        bool movingOnly,
        int expectedCount
    )
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        await SeedPaths(
            market.Id,
            ("Rising", 10m, 11m),
            ("Falling", 10m, 9m),
            ("Flat", 10m, 10.9m)
        );

        var query = new GetMarketForecastInput(market.Id, Take: 10, MovingOnly: movingOnly);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.TotalCount.ShouldBe(expectedCount);
        result.Items.Any(i => i.SymbolName == "Flat").ShouldBe(!movingOnly);
    }

    [Fact]
    public async Task Handle_WhenFilteredBySymbolName_ShouldReturnOnlyMatchingSymbols()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            new Taxes(null)
        );
        await _dbContext.SeedData(market);

        await SeedForecast(market.Id, "Gold", 105m);
        await SeedForecast(market.Id, "Silver", 110m);

        var query = new GetMarketForecastInput(
            market.Id,
            Take: 10,
            Filter: ["SymbolName:like:gold"]
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.TotalCount.ShouldBe(1);
        result.Items.Single().SymbolName.ShouldBe("Gold");
    }

    [Theory]
    [InlineData("symbolName")]
    [InlineData("symbolSubcode")]
    [InlineData("generatedAt")]
    [InlineData("latest.averagePrice")]
    [InlineData("dayOne.averagePrice")]
    [InlineData("daySeven.averagePrice")]
    [InlineData("pathMargin")]
    [InlineData("pathReturn")]
    [InlineData("dayOne.margin")]
    [InlineData("dayOne.gain")]
    [InlineData("dayTwo.averagePrice")]
    [InlineData("dayTwo.margin")]
    [InlineData("dayTwo.gain")]
    public async Task Handle_WhenSortedByATableColumn_ShouldKnowTheField(string field)
    {
        // Arrange
        var market = Market.Create(_fixture.Create<Id<Market>>(), "Market", new Taxes(null));
        await _dbContext.SeedData(market);
        await SeedPaths(market.Id, ("Gold", 1000m, 1050m), ("Silver", 100m, 120m));

        var query = new GetMarketForecastInput(market.Id, SortField: field, SortDirection: "asc");

        // Act & Assert
        await Should.NotThrowAsync(() => _handler.Handle(query, CancellationToken.None));
    }

    private async Task<Forecast> SeedForecast(
        Id<Market> marketId,
        string symbolName,
        decimal dayOneAveragePrice,
        decimal latestAveragePrice = 100m,
        DateTimeOffset? generatedAt = null
    )
    {
        var (symbol, forecast) = CreateForecast(
            marketId,
            symbolName,
            dayOneAveragePrice,
            dayOneAveragePrice,
            latestAveragePrice
        );

        if (generatedAt is { } createdAt)
        {
            forecast.WithCreatedAt(createdAt);
        }

        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(forecast);

        return forecast;
    }

    /// <summary>
    ///     Seeds forecasts moving linearly from day one's price to day seven's. They are saved
    ///     together because the in-memory provider returns the predictions of owners saved in later
    ///     batches in reverse order.
    /// </summary>
    private async Task<List<Forecast>> SeedPaths(
        Id<Market> marketId,
        params (string SymbolName, decimal DayOne, decimal DaySeven)[] paths
    )
    {
        var seeded = paths
            .Select(p => CreateForecast(marketId, p.SymbolName, p.DayOne, p.DaySeven))
            .ToList();

        await _dbContext.SeedData([.. seeded.Select(s => s.Symbol)]);
        await _dbContext.SeedData([.. seeded.Select(s => s.Forecast)]);

        return [.. seeded.Select(s => s.Forecast)];
    }

    private (Symbol Symbol, Forecast Forecast) CreateForecast(
        Id<Market> marketId,
        string symbolName,
        decimal dayOneAveragePrice,
        decimal daySevenAveragePrice,
        decimal latestAveragePrice = 100m
    )
    {
        var symbol = Symbol.Create(
            new Id<Symbol>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            null,
            symbolName,
            marketId,
            new AdditionalFields()
        );

        var predictions = Enumerable
            .Range(0, 7)
            .Select(day =>
            {
                var price =
                    dayOneAveragePrice + (daySevenAveragePrice - dayOneAveragePrice) * day / 6;
                return new ForecastPoint(price, price - 10m, price + 10m, 400m);
            })
            .ToList();

        var forecast = Forecast.Create(
            new Id<Forecast>(Guid.NewGuid().ToString()),
            marketId,
            symbol.Id,
            new ForecastPoint(latestAveragePrice, 90m, 110m, 500m),
            predictions
        );

        return (symbol, forecast);
    }
}
