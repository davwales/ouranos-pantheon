using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Positions.Exits;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Shared.Domain.Positions.Exits;

public sealed class RecentPricesTests
{
    private static readonly ExitOptions Options = new() { MinTrades = 4 };

    [Fact]
    public void From_WhenVolumesAreEqual_ShouldReadPricesAtTheirShareOfVolume()
    {
        // Arrange
        var trades = Enumerable.Range(1, 100).Select(p => ((decimal)p, 1m)).Reverse();

        // Act
        var prices = RecentPrices.From(trades, Options);

        // Assert
        prices.ShouldBe(new RecentPrices(Quick: 25m, Market: 50m, Patient: 90m));
    }

    [Fact]
    public void From_WhenOneOutlierTradedLittle_ShouldNotMoveThePrices()
    {
        // Arrange
        (decimal, decimal)[] trades = [(100m, 50m), (101m, 50m), (102m, 50m), (900m, 1m)];

        // Act
        var prices = RecentPrices.From(trades, Options);

        // Assert
        prices.ShouldBe(new RecentPrices(Quick: 100m, Market: 101m, Patient: 102m));
    }

    [Fact]
    public void From_WhenTooFewTrades_ShouldReturnNull()
    {
        // Arrange
        (decimal, decimal)[] trades = [(100m, 5m), (101m, 5m), (102m, 5m)];

        // Act
        var prices = RecentPrices.From(trades, Options);

        // Assert
        prices.ShouldBeNull();
    }

    [Fact]
    public void From_WhenNothingTraded_ShouldReturnNullEvenWithoutAMinimum()
    {
        // Arrange
        (decimal, decimal)[] trades = [(100m, 0m)];

        // Act
        var prices = RecentPrices.From(trades, Options with { MinTrades = 0 });

        // Assert
        prices.ShouldBeNull();
    }
}
