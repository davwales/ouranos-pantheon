using Ouranos.Pantheon.Modules.Plutus.Features.DataLoaders.Shared;

namespace Ouranos.Pantheon.Modules.Plutus.Tests.Features.DataLoaders.Shared;

public sealed class TradeIdsTests
{
    [Fact]
    public void FromKey_WhenKeyIsTheSame_ShouldReturnTheSameGuid()
    {
        // Act
        var first = TradeIds.FromKey("key");
        var second = TradeIds.FromKey("key");

        // Assert
        second.ShouldBe(first);
        Guid.TryParse(first.Value, out _).ShouldBeTrue();
    }

    [Fact]
    public void FromKey_WhenKeysDiffer_ShouldReturnDifferentIds()
    {
        // Act
        var first = TradeIds.FromKey("key");
        var second = TradeIds.FromKey("other");

        // Assert
        second.ShouldNotBe(first);
    }
}
