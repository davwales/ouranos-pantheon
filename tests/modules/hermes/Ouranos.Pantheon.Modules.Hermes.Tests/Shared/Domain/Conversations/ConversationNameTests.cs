using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared.Domain.Conversations;

public sealed class ConversationNameTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    public void FromText_WhenTextIsBlank_ShouldReturnNull(string? text)
    {
        // Act
        var result = ConversationName.FromText(text);

        // Assert
        result.ShouldBeNull();
    }

    [Fact]
    public void FromText_WhenTextSpansLines_ShouldCollapseItToOneLine()
    {
        // Act
        var result = ConversationName.FromText("  Plan a trip\n\n to   Japan\t");

        // Assert
        result.ShouldBe("Plan a trip to Japan");
    }

    [Fact]
    public void FromText_WhenTextIsExactlyTheMaxLength_ShouldKeepItWhole()
    {
        // Arrange
        var text = new string('a', ConversationName.MaxLength);

        // Act
        var result = ConversationName.FromText(text);

        // Assert
        result.ShouldBe(text);
    }

    [Fact]
    public void FromText_WhenTextIsTooLong_ShouldCutAtAWordBoundary()
    {
        // Arrange
        var text =
            "What is the best way to learn about ownership and borrowing in the Rust language?";

        // Act
        var result = ConversationName.FromText(text);

        // Assert
        result.ShouldBe("What is the best way to learn about ownership and borrowing…");
        result.Length.ShouldBeLessThanOrEqualTo(ConversationName.MaxLength);
    }

    [Fact]
    public void FromText_WhenALongTextHasNoSpaces_ShouldCutAtTheMaxLength()
    {
        // Arrange
        var text = new string('a', ConversationName.MaxLength + 20);

        // Act
        var result = ConversationName.FromText(text);

        // Assert
        result.ShouldBe($"{new string('a', ConversationName.MaxLength - 1)}…");
    }
}
