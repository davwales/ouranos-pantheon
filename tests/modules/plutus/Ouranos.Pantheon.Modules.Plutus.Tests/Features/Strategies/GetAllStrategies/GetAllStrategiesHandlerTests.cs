using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllStrategies;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllStrategies.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Strategies.GetAllStrategies;

public sealed class GetAllStrategiesHandlerTests
{
    private readonly IFixture _fixture = new Fixture();
    private readonly GetAllStrategiesHandler _handler;
    private readonly ILogger<GetAllStrategiesHandler> _logger = Substitute.For<
        ILogger<GetAllStrategiesHandler>
    >();
    private readonly PlutusDbContext _dbContext;

    public GetAllStrategiesHandlerTests()
    {
        _fixture.Customize(new IdCustomization());
        _dbContext = DbContextExtensions.Mock<PlutusDbContext>();
        _handler = new GetAllStrategiesHandler(
            _logger,
            _dbContext,
            Options.Create(new QueryOptions())
        );
    }

    [Fact]
    public async Task Handle_WhenHappyPath_ShouldReturnStrategiesForMarket()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.SaveChangesAsync();

        var query = new GetAllStrategiesInput(marketId);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.ShouldNotBeEmpty();
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_WhenStrategyHasCompletedBacktests_ShouldReturnLatestBacktestBudgetAndDate()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());
        var baseTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.Backtests.AddRangeAsync(
            CreateBacktest(strategy, 1000m, completed: true).WithCreatedAt(baseTime),
            CreateBacktest(strategy, 2500m, completed: true).WithCreatedAt(baseTime.AddDays(1)),
            CreateBacktest(strategy, 9999m, completed: false).WithCreatedAt(baseTime.AddDays(2))
        );
        await _dbContext.SaveChangesAsync();

        var query = new GetAllStrategiesInput(marketId);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.BacktestCount.ShouldBe(2);
        item.LastBacktestBudget.ShouldBe(2500m);
        item.LastBacktestAt.ShouldBe(baseTime.AddDays(1));
    }

    [Fact]
    public async Task Handle_WhenLatestRunIsABacktest_ShouldReturnItsOwnReturnAndWinRate()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());
        var results = new BacktestResults { TotalReturnPercent = 0.04m, WinRate = 0.6m };
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.Backtests.AddAsync(CreateBacktest(strategy, 1000m, results));
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await _handler.Handle(
            new GetAllStrategiesInput(marketId),
            CancellationToken.None
        );

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.LastBacktestReturn.ShouldBe(0.04m);
        item.LastBacktestWinRate.ShouldBe(0.6m);
        item.LastBacktestIsHeldOut.ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_WhenLatestRunIsAnOptimization_ShouldReturnHeldOutReturnAndWinRate()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());

        var results = new BacktestResults
        {
            TotalReturnPercent = 0.26m,
            WinRate = 0.7m,
            OutSampleResults = new BacktestResults { TotalReturnPercent = -0.019m, WinRate = 0.4m },
        };

        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.Backtests.AddAsync(CreateBacktest(strategy, 1000m, results));
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await _handler.Handle(
            new GetAllStrategiesInput(marketId),
            CancellationToken.None
        );

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.LastBacktestReturn.ShouldBe(-0.019m);
        item.LastBacktestWinRate.ShouldBe(0.4m);
        item.LastBacktestIsHeldOut.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenStrategyHasNoCompletedBacktests_ShouldReturnNullLatestBacktest()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.Backtests.AddAsync(CreateBacktest(strategy, 1000m, completed: false));
        await _dbContext.SaveChangesAsync();

        var query = new GetAllStrategiesInput(marketId);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.BacktestCount.ShouldBe(0);
        item.LastBacktestBudget.ShouldBeNull();
        item.LastBacktestAt.ShouldBeNull();
    }

    [Fact]
    public async Task Handle_WhenNoStrategiesForMarket_ShouldReturnEmpty()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var otherMarketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(otherMarketId, "Test", null, StrategyTestFactory.Swing());
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.SaveChangesAsync();

        var query = new GetAllStrategiesInput(marketId);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var query = new GetAllStrategiesInput(_fixture.Create<Id<Market>>());
        var cancellationToken = new CancellationToken(true);

        // Act
        var get = async () => await _handler.Handle(query, cancellationToken);

        // Assert
        await get.ShouldThrowAsync<OperationCanceledException>();
    }

    private static Backtest CreateBacktest(Strategy strategy, decimal budget, bool completed)
    {
        return CreateBacktest(strategy, budget, completed ? new BacktestResults() : null);
    }

    private static Backtest CreateBacktest(
        Strategy strategy,
        decimal budget,
        BacktestResults? results
    )
    {
        var backtest = Backtest.Create(
            strategy.Id,
            strategy.MarketId,
            DateTimeOffset.UtcNow.AddDays(-30),
            DateTimeOffset.UtcNow,
            budget,
            new BacktestRunSettings(),
            strategy
        );

        if (results is not null)
        {
            backtest.MarkRunning();
            backtest.Complete(results);
        }

        return backtest;
    }

    [Theory]
    [InlineData("name")]
    [InlineData("backtestCount")]
    [InlineData("lastBacktestReturn")]
    [InlineData("lastBacktestWinRate")]
    [InlineData("isActive")]
    [InlineData("createdAt")]
    public async Task Handle_WhenSortedByATableColumn_ShouldKnowTheField(string field)
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var query = new GetAllStrategiesInput(marketId, SortField: field, SortDirection: "asc");

        // Act & Assert
        await Should.NotThrowAsync(() => _handler.Handle(query, CancellationToken.None));
    }
}
