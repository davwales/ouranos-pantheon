using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator;
using Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Forecasts;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;
using MlForecastPoint = Ouranos.Pantheon.Modules.Plutus.Features.Forecasts.ForecastGenerator.Schemas.ForecastModelPoint;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Forecasts.ForecastGenerator;

public sealed class ForecastGeneratorJobTests
{
    private readonly ILogger<ForecastGeneratorJob> _logger = Substitute.For<
        ILogger<ForecastGeneratorJob>
    >();
    private readonly PlutusDbContext _dbContext;
    private readonly IForecastModelClient _mlClient = Substitute.For<IForecastModelClient>();
    private readonly ForecastGeneratorJob _job;

    public ForecastGeneratorJobTests()
    {
        _dbContext = DbContextExtensions.Mock<PlutusDbContext>();
        _job = CreateJob(batchSize: 500);
    }

    private ForecastGeneratorJob CreateJob(int batchSize)
    {
        return new ForecastGeneratorJob(
            _logger,
            _dbContext,
            _mlClient,
            Options.Create(
                new PlutusOptions
                {
                    Forecasting = new ForecastingOptions(
                        IsEnabled: true,
                        NumPredictions: 7,
                        HistoryDays: 30,
                        BatchSize: batchSize,
                        ModelName: "plutus-forecasting-v2",
                        MinimumPathMove: 1m
                    ),
                }
            )
        );
    }

    [Fact]
    public async Task Execute_WhenNoForecastableMarkets_ShouldNotCallMlClient()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: false);
        await _dbContext.SeedData(market);

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .DidNotReceive()
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenNoTradeData_ShouldNotCallMlClient()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .DidNotReceive()
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Execute_WhenTradeDataExists_ShouldCallMlClientAndSaveForecasts()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(trades);

        var mlPredictions = CreateMlPredictions(count: 7);
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(1)
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());

        _dbContext.Forecasts.Count().ShouldBe(1);

        var forecast = _dbContext.Forecasts.Single();
        forecast.MarketId.ShouldBe(market.Id);
        forecast.SymbolId.ShouldBe(symbol.Id);

        _dbContext.ForecastRuns.Count().ShouldBe(1);
        var run = _dbContext.ForecastRuns.Single();
        run.ModelName.ShouldBe("plutus-forecasting-v2");

        _dbContext.ForecastRecords.Count().ShouldBe(7);
        var targetBase = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        foreach (var record in _dbContext.ForecastRecords)
        {
            record.RunId.ShouldBe(run.Id);
            record.ModelName.ShouldBe("plutus-forecasting-v2");
            record.SymbolId.ShouldBe(symbol.Id);
            record.MarketId.ShouldBe(market.Id);
            record.TargetAt.ShouldBe(targetBase.AddDays(record.HorizonDays - 1));
        }
    }

    [Fact]
    public async Task Execute_WhenTradeDataExists_ShouldPassCorrectSymbolCountToMlClient()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbolA = CreateSymbol(market.Id);
        var symbolB = CreateSymbol(market.Id);
        var tradesA = CreateTrades(symbolA.Id);
        var tradesB = CreateTrades(symbolB.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbolA, symbolB);
        await _dbContext.SeedData([.. tradesA, .. tradesB]);

        var mlPredictions = CreateMlPredictions(count: 7);
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions, mlPredictions })
            );

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(1)
            .ForecastAsync(
                Arg.Is<ForecastModelRequest>(r =>
                    r.Points.Count == 2
                    && r.NumPredictions == 7
                    && r.Model == "plutus-forecasting-v2"
                ),
                Arg.Any<CancellationToken>()
            );

        _dbContext.Forecasts.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Execute_WhenOnlyOneSymbolHasTradeData_ShouldOnlyForecastThatSymbol()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbolWithTrades = CreateSymbol(market.Id);
        var symbolWithoutTrades = CreateSymbol(market.Id);
        var trades = CreateTrades(symbolWithTrades.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbolWithTrades, symbolWithoutTrades);
        await _dbContext.SeedData(trades);

        var mlPredictions = CreateMlPredictions(count: 7);
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(1)
            .ForecastAsync(
                Arg.Is<ForecastModelRequest>(r => r.Points.Count == 1),
                Arg.Any<CancellationToken>()
            );

        _dbContext.Forecasts.Count().ShouldBe(1);
        _dbContext.Forecasts.Single().SymbolId.ShouldBe(symbolWithTrades.Id);
    }

    [Fact]
    public async Task Execute_WhenSymbolHasAForecastFromAnEarlierDay_ShouldRetainItAndAddNew()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);

        var existingForecast = Forecast.Create(
            new Id<Forecast>(Guid.NewGuid().ToString()),
            market.Id,
            symbol.Id,
            new ForecastPoint(50m, 40m, 60m, 100m),
            CreateDomainPredictions(count: 7)
        );
        existingForecast.WithCreatedAt(DateTimeOffset.UtcNow.AddDays(-1));

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(trades);
        await _dbContext.SeedData(existingForecast);

        var mlPredictions = CreateMlPredictions(count: 7);
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        _dbContext.Forecasts.Count().ShouldBe(2);
        _dbContext.Forecasts.ShouldContain(f => f.Id == existingForecast.Id);
        _dbContext.Forecasts.ShouldContain(f => f.Id != existingForecast.Id);
    }

    [Fact]
    public async Task Execute_WhenRunTwiceOnTheSameDay_ShouldNotForecastTheSameSymbolAgain()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(CreateTrades(symbol.Id));

        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(new List<List<MlForecastPoint>> { CreateMlPredictions(7) })
            );

        await _job.Execute(CancellationToken.None);

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(1)
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());
        _dbContext.Forecasts.Count().ShouldBe(1);
        _dbContext.ForecastRecords.Count().ShouldBe(7);
        _dbContext.ForecastRuns.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Execute_WhenABatchFails_ShouldSaveTheOtherBatchesAndFailTheRun()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbolA = CreateSymbol(market.Id);
        var symbolB = CreateSymbol(market.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbolA);
        await _dbContext.SeedData(symbolB);
        await _dbContext.SeedData(CreateTrades(symbolA.Id));
        await _dbContext.SeedData(CreateTrades(symbolB.Id));

        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<List<List<MlForecastPoint>>>(new HttpRequestException()),
                _ => Task.FromResult(new List<List<MlForecastPoint>> { CreateMlPredictions(7) })
            );

        var job = CreateJob(batchSize: 1);

        // Act
        var execute = () => job.Execute(CancellationToken.None);
        var exception = await execute.ShouldThrowAsync<InvalidOperationException>();

        // Assert
        exception.Message.ShouldContain("1 forecast batches failed");
        _dbContext.Forecasts.Count().ShouldBe(1);
        _dbContext.ForecastRecords.Count().ShouldBe(7);
    }

    [Fact]
    public async Task Execute_WhenRunAgainAfterAFailedBatch_ShouldForecastOnlyTheMissingSymbols()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbolA = CreateSymbol(market.Id);
        var symbolB = CreateSymbol(market.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbolA);
        await _dbContext.SeedData(symbolB);
        await _dbContext.SeedData(CreateTrades(symbolA.Id));
        await _dbContext.SeedData(CreateTrades(symbolB.Id));

        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<List<List<MlForecastPoint>>>(new HttpRequestException()),
                _ => Task.FromResult(new List<List<MlForecastPoint>> { CreateMlPredictions(7) })
            );

        var job = CreateJob(batchSize: 1);
        var firstRun = () => job.Execute(CancellationToken.None);
        await firstRun.ShouldThrowAsync<InvalidOperationException>();

        // Act
        await job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(3)
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());
        _dbContext.Forecasts.Select(f => f.SymbolId).Distinct().Count().ShouldBe(2);
        _dbContext.Forecasts.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Execute_WhenModelReturnsTheWrongNumberOfForecasts_ShouldSaveNothingAndFailTheRun()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(CreateTrades(symbol.Id));

        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>>()));

        // Act
        var execute = () => _job.Execute(CancellationToken.None);
        await execute.ShouldThrowAsync<InvalidOperationException>();

        // Assert
        _dbContext.Forecasts.Count().ShouldBe(0);
        _dbContext.ForecastRuns.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Execute_WhenCancelledDuringTheModelRequest_ShouldPropagateTheCancellation()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(CreateTrades(symbol.Id));

        using var cancellation = new CancellationTokenSource();
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns<Task<List<List<MlForecastPoint>>>>(_ =>
            {
                cancellation.Cancel();
                throw new OperationCanceledException(cancellation.Token);
            });

        // Act & Assert
        var execute = () => _job.Execute(cancellation.Token);
        await execute.ShouldThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task Execute_WhenModelReturnsNonPositivePredictedPrice_ShouldSkipSymbol()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(trades);

        var mlPredictions = CreateMlPredictions(count: 7);
        mlPredictions[3] = mlPredictions[3] with { AveragePrice = 0m };
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        _dbContext.Forecasts.Count().ShouldBe(0);
        _dbContext.ForecastRecords.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Execute_WhenDayHasOnlyZeroVolumeTrades_ShouldUsePlainAveragePrice()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);
        var zeroVolumeDay = trades[^1].Timestamp;
        trades[^1] = Trade.Create(
            new Id<Trade>(Guid.NewGuid().ToString()),
            symbol.Id,
            100m,
            0m,
            zeroVolumeDay
        );
        var secondZeroVolumeTrade = Trade.Create(
            new Id<Trade>(Guid.NewGuid().ToString()),
            symbol.Id,
            200m,
            0m,
            zeroVolumeDay.AddHours(1)
        );

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData([.. trades, secondZeroVolumeTrade]);

        var mlPredictions = CreateMlPredictions(count: 7);
        _mlClient
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { mlPredictions }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .Received(1)
            .ForecastAsync(
                Arg.Is<ForecastModelRequest>(r =>
                    r.Points.Count == 1
                    && r.Points[0][r.Points[0].Count - 1].AveragePrice == 150m
                    && r.Points[0][r.Points[0].Count - 1].Volume == 0m
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Execute_WhenDaysHaveNoTrades_ShouldRepeatThePreviousDay()
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData([.. trades.Where((_, i) => i is not (0 or 22 or 23))]);

        ForecastModelRequest? request = null;
        _mlClient
            .ForecastAsync(
                Arg.Do<ForecastModelRequest>(r => request = r),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult(new List<List<MlForecastPoint>> { CreateMlPredictions(7) }));

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        var history = request.ShouldNotBeNull().Points.ShouldHaveSingleItem();
        history.Count.ShouldBe(30);
        history[0].AveragePrice.ShouldBe(101m);
        history[1].AveragePrice.ShouldBe(101m);
        history[21].AveragePrice.ShouldBe(121m);
        history[22].ShouldBe(history[21]);
        history[23].ShouldBe(history[21]);
        history[24].AveragePrice.ShouldBe(124m);
        _dbContext.Forecasts.Count().ShouldBe(1);
    }

    [Theory]
    [InlineData(5, 4)]
    [InlineData(29, 1)]
    public async Task Execute_WhenHistoryHasTooManyGapsOrNoLatestDay_ShouldSkipTheSymbol(
        int firstMissingDay,
        int missingDays
    )
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        var symbol = CreateSymbol(market.Id);
        var trades = CreateTrades(symbol.Id);

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData([
            .. trades.Where((_, i) => i < firstMissingDay || i >= firstMissingDay + missingDays),
        ]);

        // Act
        await _job.Execute(CancellationToken.None);

        // Assert
        await _mlClient
            .DidNotReceive()
            .ForecastAsync(Arg.Any<ForecastModelRequest>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Execute_WhenNoSymbolCanBeForecast_ShouldFailUnlessTodayAlreadyHasForecasts(
        int daysSinceLastRun,
        bool shouldFail
    )
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        await _dbContext.SeedData(market);
        await _dbContext.SeedData(CreateSymbol(market.Id));
        await _dbContext.SeedData(
            ForecastRun.Create(
                new Id<ForecastRun>(Guid.NewGuid().ToString()),
                "plutus-forecasting-v2",
                DateTimeOffset.UtcNow.AddDays(-daysSinceLastRun)
            )
        );

        // Act
        var exception = await Record.ExceptionAsync(() => _job.Execute(CancellationToken.None));

        // Assert
        (exception is InvalidOperationException).ShouldBe(shouldFail);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 1)]
    public async Task Execute_WhenThePreviousRunIsOlderThanYesterday_ShouldWarnAboutMissedRuns(
        int daysSinceLastRun,
        int expectedWarnings
    )
    {
        // Arrange
        var market = CreateMarket(isForecastingEnabled: true);
        await _dbContext.SeedData(market);
        await _dbContext.SeedData(CreateSymbol(market.Id));
        await _dbContext.SeedData(
            ForecastRun.Create(
                new Id<ForecastRun>(Guid.NewGuid().ToString()),
                "plutus-forecasting-v1",
                DateTimeOffset.UtcNow.AddDays(-daysSinceLastRun)
            )
        );

        // Act
        await Should.ThrowAsync<InvalidOperationException>(() =>
            _job.Execute(CancellationToken.None)
        );

        // Assert
        _logger
            .ReceivedCalls()
            .Count(call =>
                call.GetMethodInfo().Name == nameof(ILogger.Log)
                && (LogLevel?)call.GetArguments()[0] == LogLevel.Warning
            )
            .ShouldBe(expectedWarnings);
    }

    private static Market CreateMarket(bool isForecastingEnabled)
    {
        return Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            "Test Market",
            new Taxes(null),
            isForecastingEnabled
        );
    }

    private static Symbol CreateSymbol(Id<Market> marketId)
    {
        return Symbol.Create(
            new Id<Symbol>(Guid.NewGuid().ToString()),
            Guid.NewGuid().ToString(),
            null,
            "Test Symbol",
            marketId,
            new AdditionalFields()
        );
    }

    private static Trade[] CreateTrades(Id<Symbol> symbolId)
    {
        var targetBase = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        return
        [
            .. Enumerable
                .Range(0, 30)
                .Select(i =>
                    Trade.Create(
                        new Id<Trade>(Guid.NewGuid().ToString()),
                        symbolId,
                        100m + i,
                        10m,
                        targetBase.AddDays(-(30 - i))
                    )
                ),
        ];
    }

    private static List<MlForecastPoint> CreateMlPredictions(int count)
    {
        return
        [
            .. Enumerable.Range(0, count).Select(_ => new MlForecastPoint(100m, 90m, 110m, 50m)),
        ];
    }

    private static List<ForecastPoint> CreateDomainPredictions(int count)
    {
        return [.. Enumerable.Range(0, count).Select(_ => new ForecastPoint(100m, 90m, 110m, 50m))];
    }
}
