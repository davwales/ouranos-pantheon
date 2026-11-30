using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Scopes;

public sealed class ConversationImagesTests
{
    private static readonly ConversationImage Fox = new(
        new Id<GeneratedImage>("6f9619ff-8b86-d011-b42d-00c04fc964ff"),
        "A fox"
    );

    private static readonly ConversationImage Owl = new(
        new Id<GeneratedImage>("7c9e6679-7425-40de-944b-e07fc1f90ae7"),
        "An owl"
    );

    private static readonly ConversationImages Images = new([Fox, Owl], null, Owl);

    [Theory]
    [InlineData("img_6f9619")]
    [InlineData("IMG_6F9619")]
    [InlineData("6f9619")]
    [InlineData("image img_6f9619.")]
    public void FindByRef_WhenTheRefIsKnown_ShouldReturnItsImage(string imageRef)
    {
        // Arrange & Act
        var image = Images.FindByRef(imageRef);

        // Assert
        image.ShouldBe(Fox);
    }

    [Theory]
    [InlineData("img_000000")]
    [InlineData("img_6f9619ff")]
    [InlineData("image 1")]
    [InlineData("")]
    public void FindByRef_WhenTheRefIsUnknown_ShouldReturnNull(string imageRef)
    {
        // Arrange & Act
        var image = Images.FindByRef(imageRef);

        // Assert
        image.ShouldBeNull();
    }

    [Fact]
    public void Find_ShouldReturnTheImageWithThatId()
    {
        // Arrange & Act & Assert
        Images.Find(Owl.Id).ShouldBe(Owl);
        Images.Find(new Id<GeneratedImage>("missing")).ShouldBeNull();
    }
}
