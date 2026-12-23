using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits;
using Ouranos.Pantheon.Modules.Plutus.Features.Positions.GetPositionExits.Schemas;
using Ouranos.Pantheon.Modules.Plutus.Shared.Database;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Markets;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Symbols;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Trades;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Positions.GetPositionExits;

public sealed class GetPositionExitsHandlerTests
{
    private readonly IFixture _fixture = new Fixture();
    private readonly PlutusDbContext _dbContext = DbContextExtensions.Mock<PlutusDbContext>();
    private readonly GetPositionExitsHandler _handler;
    private readonly Market _market;

    public GetPositionExitsHandlerTests()
    {
        _fixture.Customize(new IdCustomization());
        _handler = new GetPositionExitsHandler(
            Substitute.For<ILogger<GetPositionExitsHandler>>(),
            _dbContext,
            Options.Create(new ExitOptions { MinTrades = 1, GraceDays = 0 })
        );
        _market = Market.Create(
            _fixture.Create<Id<Market>>(),
            "Market",
            new Taxes(new FlatTax(1m, 5_000_000m, 0.02m))
        );
        _dbContext.Markets.Add(_market);
    }

    [Fact]
    public async Task Handle_WhenPriceRose_ShouldSuggestSellingWithTheProfitAfterTax()
    {
        // Arrange
        var symbol = AddSymbol("Riser");
        var buy = AddBought(symbol, cost: 1_000m, quantity: 3m);
        AddTrade(symbol, price: 1_100m, hoursAgo: 1);
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await Handle();

        // Assert
        var exit = result.Exits.ShouldHaveSingleItem();
        exit.PositionId.ShouldBe(buy.Id);
        exit.SymbolName.ShouldBe("Riser");
        exit.Action.ShouldBe(ExitAction.Sell);
        exit.SellPrice.ShouldBe(1_100m);
        exit.MarketPrice.ShouldBe(1_100m);
        exit.UnrealizedProfit.ShouldBe(234m);
        exit.UnrealizedReturn.ShouldBe(0.078m);
    }

    [Fact]
    public async Task Handle_WhenPartlySoldAndPartlyListed_ShouldCountOnlySoldUnitsAsGone()
    {
        // Arrange
        var symbol = AddSymbol("Partial");
        var buy = AddBought(symbol, cost: 1_000m, quantity: 10m);
        AddSell(buy, price: 1_100m, quantity: 4m, PositionStatus.Sold);
        AddSell(buy, price: 1_200m, quantity: 1m, PositionStatus.DidNotSell);
        var pending = AddSell(buy, price: 1_300m, quantity: 2m, status: null);
        AddTrade(symbol, price: 1_100m, hoursAgo: 1);
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await Handle();

        // Assert
        var exit = result.Exits.ShouldHaveSingleItem();
        exit.Quantity.ShouldBe(6m);
        exit.ListedPositionId.ShouldBe(pending.Id);
        exit.ListedPrice.ShouldBe(1_300m);
        exit.ListedQuantity.ShouldBe(2m);
    }

    [Fact]
    public async Task Handle_WhenNothingIsHeld_ShouldLeaveThePositionOut()
    {
        // Arrange
        var symbol = AddSymbol("Gone");
        var soldOut = AddBought(symbol, cost: 1_000m, quantity: 5m);
        AddSell(soldOut, price: 1_100m, quantity: 5m, PositionStatus.Sold);
        _dbContext.Positions.Add(
            Position.Create(PositionSide.Buy, _market.Id, symbol.Id, 1_000m, 1m, symbol: symbol)
        );
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await Handle();

        // Assert
        result.Exits.ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_WhenOnlyOlderTradesExist_ShouldPriceFromTheLongerWindow()
    {
        // Arrange
        var thin = AddSymbol("Thin");
        AddBought(thin, cost: 1_000m, quantity: 1m);
        AddTrade(thin, price: 1_050m, hoursAgo: 72);
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await Handle();

        // Assert
        result.Exits.ShouldHaveSingleItem().MarketPrice.ShouldBe(1_050m);
    }

    [Fact]
    public async Task Handle_WhenActionsDiffer_ShouldListTheOnesThatNeedAttentionFirst()
    {
        // Arrange
        var unpriced = AddSymbol("Unpriced");
        AddBought(unpriced, cost: 1_000m, quantity: 1m);
        AddTrade(unpriced, price: 1_000m, hoursAgo: 24 * 30);
        var waiting = AddSymbol("Waiting");
        AddBought(waiting, cost: 1_000m, quantity: 1m);
        AddTrade(waiting, price: 950m, hoursAgo: 1);
        var rising = AddSymbol("Rising");
        AddBought(rising, cost: 1_000m, quantity: 1m);
        AddTrade(rising, price: 1_100m, hoursAgo: 1);
        var falling = AddSymbol("Falling");
        AddBought(falling, cost: 1_000m, quantity: 1m);
        AddTrade(falling, price: 700m, hoursAgo: 1);
        await _dbContext.SaveChangesAsync();

        // Act
        var result = await Handle();

        // Assert
        result
            .Exits.Select(e => (e.SymbolName, e.Action))
            .ShouldBe([
                ("Falling", ExitAction.Cut),
                ("Rising", ExitAction.Sell),
                ("Waiting", ExitAction.Hold),
                ("Unpriced", ExitAction.NoPrice),
            ]);
        result.Exits[^1].UnrealizedProfit.ShouldBeNull();
    }

    [Fact]
    public async Task Handle_WhenMarketDoesNotExist_ShouldThrow()
    {
        // Arrange
        var query = new GetPositionExitsInput(_fixture.Create<Id<Market>>());

        // Act
        var act = () => _handler.Handle(query, CancellationToken.None);

        // Assert
        await act.ShouldThrowAsync<Ardalis.GuardClauses.NotFoundException>();
    }

    private Task<GetPositionExitsResponse> Handle()
    {
        return _handler.Handle(new GetPositionExitsInput(_market.Id), CancellationToken.None);
    }

    private Symbol AddSymbol(string name)
    {
        var symbol = Symbol.Create(
            _fixture.Create<Id<Symbol>>(),
            name,
            null,
            name,
            _market.Id,
            new AdditionalFields()
        );
        _dbContext.Symbols.Add(symbol);
        return symbol;
    }

    private Position AddBought(Symbol symbol, decimal cost, decimal quantity)
    {
        var buy = Position.Create(
            PositionSide.Buy,
            _market.Id,
            symbol.Id,
            cost,
            quantity,
            symbol: symbol
        );
        buy.Close(PositionStatus.Bought);
        _dbContext.Positions.Add(buy);
        return buy;
    }

    private Position AddSell(Position buy, decimal price, decimal quantity, PositionStatus? status)
    {
        var sell = Position.Create(
            PositionSide.Sell,
            _market.Id,
            buy.SymbolId,
            price,
            quantity,
            linkedBuyPosition: buy
        );
        if (status is { } closed)
        {
            sell.Close(closed);
        }

        _dbContext.Positions.Add(sell);
        return sell;
    }

    private void AddTrade(Symbol symbol, decimal price, int hoursAgo)
    {
        _dbContext.Trades.Add(
            Trade.Create(
                _fixture.Create<Id<Trade>>(),
                symbol.Id,
                price,
                10m,
                DateTimeOffset.UtcNow.AddHours(-hoursAgo)
            )
        );
    }
}
