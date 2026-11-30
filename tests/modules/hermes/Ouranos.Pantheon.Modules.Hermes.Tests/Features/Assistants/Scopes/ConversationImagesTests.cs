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
    public void FindMentioned_ShouldReturnEachKnownPrefixedRefOnceInOrder()
    {
        // Arrange & Act
        var mentioned = Images.FindMentioned(
            "Put the owl from IMG_7c9e66 by img_6f9619, img_7c9e66 and img_000000 on a 6f9619 facade"
        );

        // Assert
        mentioned.ShouldBe([Owl, Fox]);
    }

    [Fact]
    public void ReplaceMentions_ShouldReplaceKnownRefsOnly()
    {
        // Arrange & Act
        var text = Images.ReplaceMentions("img_6f9619 beside img_000000", image => image.Prompt);

        // Assert
        text.ShouldBe("A fox beside img_000000");
    }

    [Fact]
    public void Find_ShouldReturnTheImageWithThatId()
    {
        // Arrange & Act & Assert
        Images.Find(Owl.Id).ShouldBe(Owl);
        Images.Find(new Id<GeneratedImage>("missing")).ShouldBeNull();
    }
}
