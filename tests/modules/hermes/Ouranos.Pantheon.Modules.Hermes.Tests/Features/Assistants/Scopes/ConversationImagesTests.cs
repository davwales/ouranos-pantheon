using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Scopes;

public sealed class ConversationImagesTests
{
    private static readonly ConversationImage Fox = new(
        1,
        new Id<GeneratedImage>(Guid.NewGuid().ToString()),
        "A fox"
    );

    private static readonly ConversationImage Owl = new(
        2,
        new Id<GeneratedImage>(Guid.NewGuid().ToString()),
        "An owl"
    );

    private readonly ConversationImages _images = new([Fox, Owl], null, Owl);

    [Theory]
    [InlineData("image 2")]
    [InlineData("2")]
    [InlineData("#2")]
    [InlineData("Image 2.")]
    public void FindByName_WhenNameHoldsAKnownRef_ShouldReturnThatImage(string name)
    {
        // Act
        var image = _images.FindByName(name);

        // Assert
        image.ShouldBe(Owl);
    }

    [Theory]
    [InlineData("image 3")]
    [InlineData("image 0")]
    [InlineData("the fox")]
    [InlineData("")]
    public void FindByName_WhenNameMatchesNoImage_ShouldReturnNull(string name)
    {
        // Act
        var image = _images.FindByName(name);

        // Assert
        image.ShouldBeNull();
    }

    [Fact]
    public void FindByRef_WhenRefIsInRange_ShouldReturnThatImage()
    {
        // Act
        var image = _images.FindByRef(1);

        // Assert
        image.ShouldBe(Fox);
    }

    [Fact]
    public void Find_WhenIdIsUnknown_ShouldReturnNull()
    {
        // Act
        var image = _images.Find(new Id<GeneratedImage>(Guid.NewGuid().ToString()));

        // Assert
        image.ShouldBeNull();
    }
}
