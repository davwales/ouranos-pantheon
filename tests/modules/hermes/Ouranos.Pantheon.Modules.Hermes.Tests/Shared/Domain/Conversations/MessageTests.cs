using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared.Domain.Conversations;

public sealed class MessageTests
{
    private readonly IFixture _fixture = new Fixture();

    public MessageTests()
    {
        _fixture.Customize(new IdCustomization());
    }

    [Fact]
    public void Create_WhenHappyPath_ShouldSetExpectedProperties()
    {
        // Arrange
        var id = new Id<Message>(Guid.NewGuid().ToString());
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var content = _fixture.Create<string>();
        var role = Role.User;
        var sortOrder = _fixture.Create<int>();

        // Act
        var message = Message.Create(id, conversationId, content, role, sortOrder);

        // Assert
        message.Id.ShouldBe(id);
        message.ConversationId.ShouldBe(conversationId);
        message.Content.ShouldBe(content);
        message.Role.ShouldBe(role);
        message.SortOrder.ShouldBe(sortOrder);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WhenInvalidContent_ShouldThrowArgumentException(string? content)
    {
        // Arrange
        var id = new Id<Message>(Guid.NewGuid().ToString());
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());

        // Act
        var create = () => Message.Create(id, conversationId, content!, Role.User, 0);

        // Assert
        create.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void Create_WhenPartsProvided_ShouldKeepThemInOrder()
    {
        // Arrange
        var reasoning = ReasoningMessagePart.Create(
            new Id<MessagePart>(Guid.NewGuid().ToString()),
            "Thinking"
        );

        var text = TextMessagePart.Create(new Id<MessagePart>(Guid.NewGuid().ToString()), "Hi");

        // Act
        var message = Message.Create(
            new Id<Message>(Guid.NewGuid().ToString()),
            new Id<Conversation>(Guid.NewGuid().ToString()),
            "Hi",
            Role.Assistant,
            1,
            [reasoning, text]
        );

        // Assert
        message.Parts.ShouldBe([reasoning, text]);
        message.Parts.Select(p => p.SortOrder).ShouldBe([0, 1]);
    }

    [Fact]
    public void Create_WhenContentIsEmptyButPartsAreProvided_ShouldCreateTheMessage()
    {
        // Arrange
        var text = TextMessagePart.Create(new Id<MessagePart>(Guid.NewGuid().ToString()), "x");

        // Act
        var message = Message.Create(
            new Id<Message>(Guid.NewGuid().ToString()),
            new Id<Conversation>(Guid.NewGuid().ToString()),
            "",
            Role.Assistant,
            1,
            [text]
        );

        // Assert
        message.Content.ShouldBeEmpty();
        message.Parts.ShouldBe([text]);
    }

    [Fact]
    public void Create_WhenNoPartsProvided_ShouldHaveNoParts()
    {
        // Act
        var message = Message.Create(
            new Id<Message>(Guid.NewGuid().ToString()),
            new Id<Conversation>(Guid.NewGuid().ToString()),
            "Hi",
            Role.User,
            0
        );

        // Assert
        message.Parts.ShouldBeEmpty();
    }

    [Fact]
    public void Update_WhenCalled_ShouldReplaceEverythingButTheRole()
    {
        // Arrange
        var message = Message.Create(
            new Id<Message>(Guid.NewGuid().ToString()),
            new Id<Conversation>(Guid.NewGuid().ToString()),
            "Hi",
            Role.Assistant,
            0,
            [TextMessagePart.Create(new Id<MessagePart>(Guid.NewGuid().ToString()), "Hi")]
        );
        var parentId = new Id<Message>(Guid.NewGuid().ToString());
        var text = TextMessagePart.Create(new Id<MessagePart>(Guid.NewGuid().ToString()), "Hey");

        // Act
        message.Update("Hey", 3, [text], parentId);

        // Assert
        message.Content.ShouldBe("Hey");
        message.Role.ShouldBe(Role.Assistant);
        message.SortOrder.ShouldBe(3);
        message.ParentId.ShouldBe(parentId);
        message.Parts.ShouldBe([text]);
    }

    [Fact]
    public void Create_WhenAMessageIsItsOwnParent_ShouldThrowArgumentException()
    {
        // Arrange
        var id = new Id<Message>(Guid.NewGuid().ToString());

        // Act & Assert
        Should.Throw<ArgumentException>(() =>
            Message.Create(
                id,
                new Id<Conversation>(Guid.NewGuid().ToString()),
                "Hi",
                Role.User,
                0,
                parentId: id
            )
        );
    }
}
