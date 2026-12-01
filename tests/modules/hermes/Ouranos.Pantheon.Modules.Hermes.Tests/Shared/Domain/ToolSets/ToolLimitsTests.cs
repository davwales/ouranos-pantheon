using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared.Domain.ToolSets;

public sealed class ToolLimitsTests
{
    [Fact]
    public void Validated_WhenEveryLimitIsUnset_ShouldReturnTheLimits()
    {
        // Act & Assert
        ToolLimits.None.Validated().ShouldBe(new ToolLimits(null, null, null));
    }

    [Theory]
    [InlineData(1, 1, ToolLimits.MinOutputCharacters)]
    [InlineData(ToolLimits.MaxRounds, ToolLimits.MaxCallsPerRound, ToolLimits.MaxOutputCharacters)]
    public void Validated_WhenLimitsAreAtTheirBounds_ShouldReturnTheLimits(
        int rounds,
        int calls,
        int characters
    )
    {
        // Arrange
        var limits = new ToolLimits(rounds, calls, characters);

        // Act & Assert
        limits.Validated().ShouldBe(limits);
    }

    [Theory]
    [InlineData(0, null, null, "Tool rounds must be between 1 and 20.")]
    [InlineData(21, null, null, "Tool rounds must be between 1 and 20.")]
    [InlineData(null, 0, null, "Tool calls per round must be between 1 and 20.")]
    [InlineData(null, 21, null, "Tool calls per round must be between 1 and 20.")]
    [InlineData(null, null, 199, "Tool output characters must be between 200 and 100000.")]
    [InlineData(null, null, 100_001, "Tool output characters must be between 200 and 100000.")]
    public void Validated_WhenALimitIsOutOfRange_ShouldThrowBadRequestException(
        int? rounds,
        int? calls,
        int? characters,
        string message
    )
    {
        // Arrange
        var limits = new ToolLimits(rounds, calls, characters);

        // Act & Assert
        Should.Throw<BadRequestException>(() => limits.Validated()).Message.ShouldBe(message);
    }
}
