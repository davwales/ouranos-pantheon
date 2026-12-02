using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Strategies;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Shared.Domain.Strategies;

public sealed class RecommendationTallyTests
{
    [Fact]
    public void Rejections_WhenNothingWasRejected_ShouldBeEmpty()
    {
        // Arrange
        var tally = new RecommendationTally();

        // Act
        var rejections = tally.Rejections;

        // Assert
        rejections.ShouldBeEmpty();
    }

    [Fact]
    public void Reject_ShouldSumCountsPerGateInGateOrder()
    {
        // Arrange
        var tally = new RecommendationTally();

        // Act
        tally.Reject(RecommendationGate.BelowMargin);
        tally.Reject(RecommendationGate.NoQuote, 3);
        tally.Reject(RecommendationGate.BelowMargin, 2);

        // Assert
        tally.Rejections.ShouldBe([
            new RecommendationRejection(RecommendationGate.NoQuote, 3),
            new RecommendationRejection(RecommendationGate.BelowMargin, 3),
        ]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Reject_WhenCountIsNotPositive_ShouldIgnoreIt(int count)
    {
        // Arrange
        var tally = new RecommendationTally();

        // Act
        tally.Reject(RecommendationGate.Illiquid, count);

        // Assert
        tally.Rejections.ShouldBeEmpty();
    }
}
