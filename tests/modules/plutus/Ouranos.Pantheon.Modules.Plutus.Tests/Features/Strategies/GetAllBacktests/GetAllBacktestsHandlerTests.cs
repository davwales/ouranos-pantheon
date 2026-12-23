using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllBacktests;
using Ouranos.Pantheon.Modules.Plutus.Features.Strategies.GetAllBacktests.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Strategies.GetAllBacktests;

public sealed class GetAllBacktestsHandlerTests
{
    private readonly IFixture _fixture = new Fixture();
    private readonly GetAllBacktestsHandler _handler;
    private readonly ILogger<GetAllBacktestsHandler> _logger = Substitute.For<
        ILogger<GetAllBacktestsHandler>
    >();
    private readonly PlutusDbContext _dbContext;
    private readonly IOptions<QueryOptions> _queryOptions = Substitute.For<
        IOptions<QueryOptions>
    >();

    public GetAllBacktestsHandlerTests()
    {
        _fixture.Customize(new IdCustomization());
        _dbContext = DbContextExtensions.Mock<PlutusDbContext>();

        _queryOptions.Value.Returns(
            new QueryOptions
            {
                MaxSkip = 1000,
                MinPageSize = 1,
                MaxPageSize = 100,
            }
        );

        _handler = new GetAllBacktestsHandler(_logger, _dbContext, _queryOptions);
    }

    [Fact]
    public async Task Handle_WhenHappyPath_ShouldReturnBacktestsForStrategy()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(
            marketId,
            "Test Strategy",
            null,
            StrategyTestFactory.Swing()
        );
        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.SaveChangesAsync();

        var backtest1 = Backtest.Create(
            strategy.Id,
            marketId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(30),
            10000m,
            new BacktestRunSettings()
        );

        var backtest2 = Backtest.Create(
            strategy.Id,
            marketId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(60),
            20000m,
            new BacktestRunSettings()
        );

        await _dbContext.Backtests.AddRangeAsync(backtest1, backtest2);
        await _dbContext.SaveChangesAsync();

        var query = new GetAllBacktestsInput(strategy.Id, Skip: 0, Take: 10);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.ShouldNotBeNull();
        result.Items.ShouldNotBeNull();
        result.Items.Count().ShouldBe(2);
        result.TotalCount.ShouldBe(2);
        result.Skip.ShouldBe(0);
        result.Take.ShouldBe(10);
    }

    [Fact]
    public async Task Handle_WhenOptimizationCompleted_ShouldReturnItsHeldOutReturn()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategy = Strategy.Create(marketId, "Test", null, StrategyTestFactory.Swing());

        var backtest = Backtest.Create(
            strategy.Id,
            marketId,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(30),
            10000m,
            new BacktestRunSettings(Optimization: new OptimizationSettings(5, 10))
        );

        backtest.MarkRunning();
        backtest.Complete(
            new BacktestResults
            {
                TotalReturnPercent = 0.26m,
                OutSampleResults = new BacktestResults { TotalReturnPercent = -0.019m },
            }
        );

        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.Backtests.AddAsync(backtest);
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await _handler.Handle(
            new GetAllBacktestsInput(strategy.Id, Skip: 0, Take: 10),
            CancellationToken.None
        );

        // Assert
        var item = result.Items.ShouldHaveSingleItem();
        item.TotalReturnPercent.ShouldBe(0.26m);
        item.OutSampleReturnPercent.ShouldBe(-0.019m);
    }

    [Fact]
    public async Task Handle_WhenNoBacktests_ShouldReturnEmptyResponse()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();

        var strategy = Strategy.Create(
            marketId,
            "Test Strategy",
            null,
            StrategyTestFactory.Swing()
        );

        await _dbContext.Strategies.AddAsync(strategy);
        await _dbContext.SaveChangesAsync();

        var query = new GetAllBacktestsInput(strategy.Id, Skip: 0, Take: 10);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.ShouldNotBeNull();
        result.Items.ShouldBeEmpty();
        result.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var query = new GetAllBacktestsInput(_fixture.Create<Id<Strategy>>(), Skip: 0, Take: 10);
        var cancellationToken = new CancellationToken(true);

        // Act
        var run = async () => await _handler.Handle(query, cancellationToken);

        // Assert
        await run.ShouldThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData("status")]
    [InlineData("kind")]
    [InlineData("startDate")]
    [InlineData("endDate")]
    [InlineData("budget")]
    [InlineData("totalReturnPercent")]
    [InlineData("winRate")]
    [InlineData("sharpeRatio")]
    [InlineData("totalTrades")]
    [InlineData("createdAt")]
    public async Task Handle_WhenSortedByATableColumn_ShouldKnowTheField(string field)
    {
        // Arrange
        var strategyId = _fixture.Create<Id<Strategy>>();
        var query = new GetAllBacktestsInput(strategyId, SortField: field, SortDirection: "asc");

        // Act & Assert
        await Should.NotThrowAsync(() => _handler.Handle(query, CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenSortedByReturn_ShouldOrderByTheReturnTheListShows()
    {
        // Arrange
        var marketId = _fixture.Create<Id<Market>>();
        var strategyId = _fixture.Create<Id<Strategy>>();

        async Task Seed(decimal inSample, decimal? heldOut)
        {
            var backtest = Backtest.Create(
                strategyId,
                marketId,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddDays(30),
                10000m,
                new BacktestRunSettings()
            );
            backtest.MarkRunning();
            backtest.Complete(
                new BacktestResults
                {
                    TotalReturnPercent = inSample,
                    OutSampleResults = heldOut is { } value
                        ? new BacktestResults { TotalReturnPercent = value }
                        : null,
                }
            );
            await _dbContext.Backtests.AddAsync(backtest);
        }

        await Seed(0.26m, heldOut: -0.02m);
        await Seed(0.04m, heldOut: null);
        await _dbContext.SaveChangesAsync();

        var query = new GetAllBacktestsInput(
            strategyId,
            SortField: "totalReturnPercent",
            SortDirection: "desc"
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.Select(b => b.TotalReturnPercent).ShouldBe([0.04m, 0.26m]);
    }
}
