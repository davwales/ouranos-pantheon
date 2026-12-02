using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies.Trading;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Shared.Domain.Strategies.Trading;

public sealed class BacktestConcentrationTests
{
    private const decimal Budget = 1000m;

    [Fact]
    public void From_WhenOneSymbolDominates_ShouldFlagConcentration()
    {
        // Arrange
        List<BacktestPosition> positions =
        [
            Position("A", 300m),
            Position("A", 60m),
            Position("B", 40m),
            Position("C", -20m),
        ];

        // Act
        var result = BacktestConcentration.From(positions, Budget);

        // Assert
        result.ShouldBe(new BacktestConcentration(3, "Symbol A", 0.9m, 0.02m, true));
    }

    [Fact]
    public void From_WhenProfitIsSpread_ShouldNotFlagConcentration()
    {
        // Arrange
        List<BacktestPosition> positions =
        [
            Position("A", 25m),
            Position("B", 25m),
            Position("C", 25m),
            Position("D", 25m),
        ];

        // Act
        var result = BacktestConcentration.From(positions, Budget);

        // Assert
        result.ShouldBe(new BacktestConcentration(4, "Symbol A", 0.25m, 0.075m, false));
    }

    [Fact]
    public void From_WhenNetLossWithOneWinner_ShouldMeasureShareOfGrossProfit()
    {
        // Arrange
        List<BacktestPosition> positions = [Position("A", 50m), Position("B", -150m)];

        // Act
        var result = BacktestConcentration.From(positions, Budget);

        // Assert
        result.ShouldBe(new BacktestConcentration(2, "Symbol A", 1m, -0.15m, true));
    }

    [Fact]
    public void From_WhenNoSymbolIsProfitable_ShouldHaveNoTopSymbol()
    {
        // Arrange
        List<BacktestPosition> positions = [Position("A", -10m), Position("B", -20m)];

        // Act
        var result = BacktestConcentration.From(positions, Budget);

        // Assert
        result.ShouldBe(new BacktestConcentration(2, null, null, -0.03m, false));
    }

    [Fact]
    public void From_WhenSingleProfitableSymbol_ShouldAttributeAllProfitToIt()
    {
        // Arrange
        List<BacktestPosition> positions = [Position("A", 80m)];

        // Act
        var result = BacktestConcentration.From(positions, Budget);

        // Assert
        result.ShouldBe(new BacktestConcentration(1, "Symbol A", 1m, 0m, true));
    }

    [Fact]
    public void From_WhenNoPositions_ShouldReturnNull()
    {
        // Act
        var result = BacktestConcentration.From([], Budget);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void From_WhenBudgetNotPositive_ShouldReturnNull()
    {
        // Arrange
        List<BacktestPosition> positions = [Position("A", 10m)];

        // Act
        var result = BacktestConcentration.From(positions, 0m);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void ProfitBySymbol_ShouldSumPositionsPerSymbol()
    {
        // Arrange
        List<BacktestPosition> positions =
        [
            Position("A", 40m),
            Position("B", 50m),
            Position("A", -10m),
        ];

        // Act
        var result = BacktestConcentration.ProfitBySymbol(positions);

        // Assert
        result.ShouldBe([("Symbol A", 30m), ("Symbol B", 50m)]);
    }

    private static BacktestPosition Position(string symbolId, decimal profitLoss)
    {
        return new BacktestPosition() with
        {
            SymbolId = symbolId,
            SymbolName = $"Symbol {symbolId}",
            ProfitLoss = profitLoss,
        };
    }
}
