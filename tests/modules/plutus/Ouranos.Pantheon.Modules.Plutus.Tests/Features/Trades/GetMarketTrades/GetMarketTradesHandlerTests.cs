using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Trades.GetMarketTrades;
using Ouranos.Pantheon.Modules.Plutus.Features.Trades.GetMarketTrades.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;
using Snapshot = Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades.MarketTradeSnapshot;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Trades.GetMarketTrades;

public sealed class GetMarketTradesHandlerTests
{
    private readonly IFixture _fixture = new Fixture();
    private readonly GetMarketTradesHandler _handler;
    private readonly ILogger<GetMarketTradesHandler> _logger = Substitute.For<
        ILogger<GetMarketTradesHandler>
    >();
    private readonly PlutusDbContext _dbContext;

    public GetMarketTradesHandlerTests()
    {
        _fixture.Customize(new IdCustomization());

        _dbContext = DbContextExtensions.Mock<PlutusDbContext>();
        _handler = new GetMarketTradesHandler(
            _logger,
            _dbContext,
            Options.Create(new QueryOptions())
        );
    }

    [Fact]
    public async Task Handle_WhenSnapshotsExist_ShouldReturnPagedResponse()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<Taxes>()
        );

        var symbol = Symbol.Create(
            new Id<Symbol>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            "NQ",
            _fixture.Create<string>(),
            market.Id,
            new AdditionalFields()
        );

        var snapshot = new Snapshot(
            market.Id,
            symbol.Id,
            TimeFrame.OneDay,
            TotalSpent: 1000m,
            MinPrice: 1m,
            MaxPrice: 9_000m,
            TotalVolume: 10m,
            NumTransactions: 5,
            Limit: 100m,
            Tax: 180m
        )
        {
            LowPrice = 90m,
            HighPrice = 110m,
            Margin = 19m,
        };

        await _dbContext.SeedData(market);
        await _dbContext.SeedData(symbol);
        await _dbContext.SeedData(snapshot);

        var query = new GetMarketTradesInput(market.Id, TimeFrame.OneDay, Take: 10);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.ShouldNotBeNull();
        result.Items.Count().ShouldBe(1);
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_WhenFilteredBySymbolId_ShouldReturnOnlyThatSymbol()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<Taxes>()
        );

        Symbol[] symbols =
        [
            Symbol.Create(
                new Id<Symbol>(Guid.NewGuid().ToString()),
                _fixture.Create<string>(),
                null,
                _fixture.Create<string>(),
                market.Id,
                new AdditionalFields()
            ),
            Symbol.Create(
                new Id<Symbol>(Guid.NewGuid().ToString()),
                _fixture.Create<string>(),
                null,
                _fixture.Create<string>(),
                market.Id,
                new AdditionalFields()
            ),
        ];

        await _dbContext.SeedData(market);
        foreach (var symbol in symbols)
        {
            await _dbContext.SeedData(symbol);
            await _dbContext.SeedData(
                new Snapshot(
                    market.Id,
                    symbol.Id,
                    TimeFrame.OneDay,
                    TotalSpent: 1000m,
                    MinPrice: 1m,
                    MaxPrice: 9_000m,
                    TotalVolume: 10m,
                    NumTransactions: 5,
                    Limit: 100m,
                    Tax: 180m
                )
                {
                    LowPrice = 90m,
                    HighPrice = 110m,
                    Margin = 19m,
                }
            );
        }

        var query = new GetMarketTradesInput(
            market.Id,
            TimeFrame.OneDay,
            Filter: [$"SymbolId:eq:{symbols[1].Id}"]
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.ShouldHaveSingleItem().SymbolId.ShouldBe(symbols[1].Id);
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Handle_WhenFilteredByLimit_ShouldReturnOnlyMatchingSymbols()
    {
        // Arrange
        var market = Market.Create(
            new Id<Market>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<Taxes>()
        );

        await _dbContext.SeedData(market);

        decimal[] limits = [100m, 500m];
        var symbolIds = new List<Id<Symbol>>();

        foreach (var limit in limits)
        {
            var symbol = Symbol.Create(
                new Id<Symbol>(Guid.NewGuid().ToString()),
                _fixture.Create<string>(),
                null,
                _fixture.Create<string>(),
                market.Id,
                new AdditionalFields()
            );

            symbolIds.Add(symbol.Id);
            await _dbContext.SeedData(symbol);

            await _dbContext.SeedData(
                new Snapshot(
                    market.Id,
                    symbol.Id,
                    TimeFrame.OneDay,
                    TotalSpent: 1000m,
                    MinPrice: 1m,
                    MaxPrice: 9_000m,
                    TotalVolume: 10m,
                    NumTransactions: 5,
                    Limit: limit,
                    Tax: 180m
                )
                {
                    LowPrice = 90m,
                    HighPrice = 110m,
                    Margin = 19m,
                }
            );
        }

        var query = new GetMarketTradesInput(market.Id, TimeFrame.OneDay, Filter: ["limit:gt:200"]);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.ShouldHaveSingleItem().SymbolId.ShouldBe(symbolIds[1]);
    }

    [Fact]
    public async Task Handle_WhenNoSnapshots_ShouldReturnEmptyPagedResponse()
    {
        // Arrange
        var query = new GetMarketTradesInput(
            new Id<Market>(_fixture.Create<string>()),
            TimeFrame.OneDay,
            Take: 10
        );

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
        var query = new GetMarketTradesInput(
            new Id<Market>(_fixture.Create<string>()),
            TimeFrame.OneDay,
            Take: 10
        );
        var cancellationToken = new CancellationToken(true);

        // Act
        var get = async () => await _handler.Handle(query, cancellationToken);

        // Assert
        await get.ShouldThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void GetMarketTradesResponse_ComputedProperties_ShouldCalculateCorrectly()
    {
        // Arrange
        var symbolId = new Id<Symbol>(Guid.NewGuid().ToString());
        var response = new GetMarketTradesResponse(
            symbolId,
            "Symbol",
            "NQ",
            TotalSpent: 1000m,
            LowPrice: 90m,
            HighPrice: 110m,
            TotalVolume: 10m,
            NumTransactions: 5,
            Limit: 100m,
            Margin: 19m
        );

        // Act & Assert
        response.SymbolId.ShouldBe(symbolId);
        response.SymbolName.ShouldBe("Symbol");
        response.SymbolSubcode.ShouldBe("NQ");
        response.TotalSpent.ShouldBe(1000m);
        response.LowPrice.ShouldBe(90m);
        response.HighPrice.ShouldBe(110m);
        response.TotalVolume.ShouldBe(10m);
        response.NumTransactions.ShouldBe(5);
        response.Limit.ShouldBe(100m);
        response.Margin.ShouldBe(19m);
        response.AveragePrice.ShouldBe(1000m / 10m);
        response.Roi.ShouldBe(19m / 90m);
        response.TotalGain.ShouldBe(19m * 10m);
    }

    [Theory]
    [InlineData("symbolName")]
    [InlineData("symbolSubcode")]
    [InlineData("lowPrice")]
    [InlineData("highPrice")]
    [InlineData("averagePrice")]
    [InlineData("totalVolume")]
    [InlineData("limit")]
    [InlineData("margin")]
    [InlineData("totalGain")]
    [InlineData("roi")]
    public async Task Handle_WhenSortedByATableColumn_ShouldKnowTheField(string field)
    {
        // Arrange
        var marketId = await SeedNamedSymbols("A");
        var query = new GetMarketTradesInput(
            marketId,
            TimeFrame.OneDay,
            SortField: field,
            SortDirection: "asc"
        );

        // Act & Assert
        await Should.NotThrowAsync(() => _handler.Handle(query, CancellationToken.None));
    }

    [Theory]
    [InlineData("asc", new[] { "Anchor", "Bow", "Cape" })]
    [InlineData("desc", new[] { "Cape", "Bow", "Anchor" })]
    public async Task Handle_WhenSortedByName_ShouldFollowTheDirection(
        string direction,
        string[] expected
    )
    {
        // Arrange
        var marketId = await SeedNamedSymbols("Bow", "Cape", "Anchor");
        var query = new GetMarketTradesInput(
            marketId,
            TimeFrame.OneDay,
            SortField: "symbolName",
            SortDirection: direction
        );

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Items.Select(i => i.SymbolName).ShouldBe(expected);
    }

    private async Task<Id<Market>> SeedNamedSymbols(params string[] names)
    {
        var market = Market.Create(_fixture.Create<Id<Market>>(), "Market", new Taxes(null));
        await _dbContext.SeedData(market);

        foreach (var name in names)
        {
            var symbolId = _fixture.Create<Id<Symbol>>();
            await _dbContext.SeedData(
                Symbol.Create(symbolId, name, null, name, market.Id, new AdditionalFields())
            );
            await _dbContext.SeedData(
                new Snapshot(
                    market.Id,
                    symbolId,
                    TimeFrame.OneDay,
                    TotalSpent: 1000m,
                    MinPrice: 1m,
                    MaxPrice: 9_000m,
                    TotalVolume: 10m,
                    NumTransactions: 5,
                    Limit: 100m,
                    Tax: 180m
                )
                {
                    LowPrice = 90m,
                    HighPrice = 110m,
                    Margin = 19m,
                }
            );
        }

        return market.Id;
    }
}
