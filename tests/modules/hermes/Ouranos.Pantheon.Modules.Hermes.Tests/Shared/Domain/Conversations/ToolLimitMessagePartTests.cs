using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared.Domain.Conversations;

public sealed class ToolLimitMessagePartTests
{
    [Fact]
    public void Create_WhenHappyPath_ShouldSetExpectedProperties()
    {
        // Arrange
        var id = new Id<MessagePart>(Guid.NewGuid().ToString());

        // Act
        var part = ToolLimitMessagePart.Create(id, 3);

        // Assert
        part.Id.ShouldBe(id);
        part.Rounds.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WhenRoundsAreNotPositive_ShouldThrowArgumentException(int rounds)
    {
        // Act & Assert
        Should.Throw<ArgumentException>(() =>
            ToolLimitMessagePart.Create(new Id<MessagePart>(Guid.NewGuid().ToString()), rounds)
        );
    }
}
