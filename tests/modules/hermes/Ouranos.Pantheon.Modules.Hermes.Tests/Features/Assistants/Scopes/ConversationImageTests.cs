using Ouranos.Pantheon.Modules.Hermes.Features.Assistants.Scopes;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Images;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Assistants.Scopes;

public sealed class ConversationImageTests
{
    [Theory]
    [InlineData("6F9619FF-8B86-D011-B42D-00C04FC964FF", "img_6f9619")]
    [InlineData("ab-1", "img_ab1")]
    public void RefOf_ShouldCutALowercaseRefFromTheId(string id, string expected)
    {
        // Arrange & Act
        var imageRef = ConversationImage.RefOf(new Id<GeneratedImage>(id));

        // Assert
        imageRef.ShouldBe(expected);
    }

    [Fact]
    public void Ref_ShouldBeTheRefOfItsId()
    {
        // Arrange
        var id = new Id<GeneratedImage>("6f9619ff-8b86-d011-b42d-00c04fc964ff");

        // Act
        var image = new ConversationImage(id, "A fox");

        // Assert
        image.Ref.ShouldBe("img_6f9619");
    }
}
