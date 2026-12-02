using Ouranos.Pantheon.Modules.Plutus.Features.Signals.Shared;
using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Signals;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.Signals.Shared;

public class SignalClassifierTests
{
    [Theory]
    [InlineData(0.01, SignalDirection.Bullish)]
    [InlineData(-0.01, SignalDirection.Bearish)]
    [InlineData(0, SignalDirection.Neutral)]
    public void Direction_ShouldFollowTheSign(double value, SignalDirection expected)
    {
        // Arrange
        var signalValue = (decimal)value;

        // Act
        var direction = SignalClassifier.Direction(signalValue);

        // Assert
        direction.ShouldBe(expected);
    }

    [Theory]
    [InlineData(1, SignalStrength.Strong)]
    [InlineData(0.67, SignalStrength.Strong)]
    [InlineData(-0.67, SignalStrength.Strong)]
    [InlineData(0.66, SignalStrength.Medium)]
    [InlineData(0.33, SignalStrength.Medium)]
    [InlineData(-0.33, SignalStrength.Medium)]
    [InlineData(0.32, SignalStrength.Weak)]
    [InlineData(0, SignalStrength.Weak)]
    public void Strength_ShouldIncludeTheThresholdOnBothSides(double value, SignalStrength expected)
    {
        // Arrange
        var signalValue = (decimal)value;

        // Act
        var strength = SignalClassifier.Strength(signalValue);

        // Assert
        strength.ShouldBe(expected);
    }

    [Fact]
    public void Summarize_WhenNoSignals_ShouldReturnEmptySummary()
    {
        // Arrange
        (decimal, IReadOnlyList<InvestmentIntent>)[] signals = [];

        // Act
        var summary = SignalClassifier.Summarize(signals);

        // Assert
        summary.ShouldBe(new SignalSummary(0m, 0, 0, 0, false, false));
    }

    [Fact]
    public void Summarize_ShouldCountDirectionsAndRoundTheAverage()
    {
        // Arrange
        (decimal, IReadOnlyList<InvestmentIntent>)[] signals =
        [
            (1m, [InvestmentIntent.Buy]),
            (-0.5m, [InvestmentIntent.Sell]),
            (0m, [InvestmentIntent.Buy]),
        ];

        // Act
        var summary = SignalClassifier.Summarize(signals);

        // Assert
        summary.AggregatedScore.ShouldBe(0.17m);
        summary.BullishCount.ShouldBe(1);
        summary.BearishCount.ShouldBe(1);
        summary.NeutralCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(0.5, 0.2, true)]
    [InlineData(0.5, 0, false)]
    [InlineData(0.5, -0.2, false)]
    public void Summarize_ShouldFavourFlipOnlyWhenEveryFlipSignalIsPositive(
        double first,
        double second,
        bool expected
    )
    {
        // Arrange
        (decimal, IReadOnlyList<InvestmentIntent>)[] signals =
        [
            ((decimal)first, [InvestmentIntent.Flip, InvestmentIntent.Buy]),
            ((decimal)second, [InvestmentIntent.Flip]),
            (-1m, [InvestmentIntent.Sell]),
        ];

        // Act
        var summary = SignalClassifier.Summarize(signals);

        // Assert
        summary.IsFlipFavourable.ShouldBe(expected);
    }

    [Fact]
    public void Summarize_WhenNoFlipSignals_ShouldNotFavourFlip()
    {
        // Arrange
        (decimal, IReadOnlyList<InvestmentIntent>)[] signals = [(1m, [InvestmentIntent.Buy])];

        // Act
        var summary = SignalClassifier.Summarize(signals);

        // Assert
        summary.IsFlipFavourable.ShouldBeFalse();
    }

    [Theory]
    [InlineData(-0.5, 0.2, true)]
    [InlineData(-0.5, 0, false)]
    public void Summarize_ShouldFavourMerchWhenAnyMerchSignalIsPositive(
        double first,
        double second,
        bool expected
    )
    {
        // Arrange
        (decimal, IReadOnlyList<InvestmentIntent>)[] signals =
        [
            ((decimal)first, [InvestmentIntent.Sell, InvestmentIntent.Merch]),
            ((decimal)second, [InvestmentIntent.Merch]),
            (1m, [InvestmentIntent.Buy]),
        ];

        // Act
        var summary = SignalClassifier.Summarize(signals);

        // Assert
        summary.IsMerchFavourable.ShouldBe(expected);
    }
}
