using Ardalis.GuardClauses;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Loras;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.ToolSets;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Traits;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Tests.Utils.AutoFixture.IdConfiguration;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Shared.Domain.Conversations;

public sealed class ConversationTests
{
    private readonly Fixture _fixture = new();

    public ConversationTests()
    {
        _fixture.Customize(new IdCustomization());
    }

    [Fact]
    public void Create_WhenHappyPath_ShouldSetExpectedProperties()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());
        var name = _fixture.Create<string>();

        // Act
        var conversation = Conversation.Create(id, personaId, modelConfigId, [], [], name);

        // Assert
        conversation.Id.ShouldBe(id);
        conversation.PersonaId.ShouldBe(personaId);
        conversation.ModelConfigId.ShouldBe(modelConfigId);
        conversation.Name.ShouldBe(name);
        conversation.IsPublic.ShouldBeTrue();
        conversation.Messages.ShouldBeEmpty();
        conversation.Traits.ShouldBeEmpty();
        conversation.ReasoningEffort.ShouldBeNull();
        conversation.ToolSetId.ShouldBeNull();
    }

    [Fact]
    public void Create_WhenToolSetIdProvided_ShouldSetIt()
    {
        // Arrange
        var toolSetId = DatabaseExtensions.CreateId<ToolSet>();

        // Act
        var conversation = Conversation.Create(
            DatabaseExtensions.CreateId<Conversation>(),
            DatabaseExtensions.CreateId<Persona>(),
            DatabaseExtensions.CreateId<ModelConfig>(),
            [],
            [],
            toolSetId: toolSetId
        );

        // Assert
        conversation.ToolSetId.ShouldBe(toolSetId);
    }

    [Fact]
    public void Create_WhenReasoningEffortProvided_ShouldSetIt()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());

        // Act
        var conversation = Conversation.Create(
            id,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            reasoningEffort: ReasoningEffort.Low
        );

        // Assert
        conversation.ReasoningEffort.ShouldBe(ReasoningEffort.Low);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WhenNameNullOrWhitespace_ShouldDefaultToNewConversation(string? name)
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());

        // Act
        var conversation = Conversation.Create(id, personaId, modelConfigId, [], [], name);

        // Assert
        conversation.Name.ShouldBe("New Conversation");
    }

    [Fact]
    public void Create_WhenNameHasWhitespace_ShouldTrimName()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());

        // Act
        var conversation = Conversation.Create(id, personaId, modelConfigId, [], [], "  hello  ");

        // Assert
        conversation.Name.ShouldBe("hello");
    }

    [Fact]
    public void Create_WhenPersonaIdMismatch_ShouldThrowArgumentException()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());
        var mismatchedPersona = Persona.Create(
            new Id<Persona>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<string>()
        );

        // Act
        var create = () =>
            Conversation.Create(id, personaId, modelConfigId, [], [], persona: mismatchedPersona);

        // Assert
        create.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void Create_WhenModelConfigIdMismatch_ShouldThrowArgumentException()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());
        var mismatchedModel = ModelConfig.Create(
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<string>(),
            _fixture.Create<string>()
        );

        // Act
        var create = () =>
            Conversation.Create(id, personaId, modelConfigId, [], [], modelConfig: mismatchedModel);

        // Assert
        create.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void Create_WhenValidPersonaProvided_ShouldExposePersonaNavigation()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var personaId = new Id<Persona>(Guid.NewGuid().ToString());
        var modelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());
        var persona = Persona.Create(
            personaId,
            _fixture.Create<string>(),
            _fixture.Create<string>()
        );
        var modelConfig = ModelConfig.Create(
            modelConfigId,
            _fixture.Create<string>(),
            _fixture.Create<string>(),
            _fixture.Create<string>()
        );

        // Act
        var conversation = Conversation.Create(
            id,
            personaId,
            modelConfigId,
            [],
            [],
            persona: persona,
            modelConfig: modelConfig
        );

        // Assert
        conversation.Persona.ShouldBe(persona);
        conversation.ModelConfig.ShouldBe(modelConfig);
    }

    [Fact]
    public void Update_WhenHappyPath_ShouldUpdateProperties()
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var conversation = Conversation.Create(
            id,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            []
        );

        var newName = _fixture.Create<string>();
        var newPersonaId = new Id<Persona>(Guid.NewGuid().ToString());
        var newModelConfigId = new Id<ModelConfig>(Guid.NewGuid().ToString());
        var trait = Trait.Create(
            new Id<Trait>(Guid.NewGuid().ToString()),
            _fixture.Create<string>(),
            _fixture.Create<string>()
        );

        // Act
        conversation.Update(
            newName,
            newPersonaId,
            newModelConfigId,
            [trait],
            false,
            null,
            ReasoningEffort.High
        );

        // Assert
        conversation.Name.ShouldBe(newName);
        conversation.PersonaId.ShouldBe(newPersonaId);
        conversation.ModelConfigId.ShouldBe(newModelConfigId);
        conversation.Traits.Count.ShouldBe(1);
        conversation.IsPublic.ShouldBeFalse();
        conversation.ReasoningEffort.ShouldBe(ReasoningEffort.High);
    }

    [Fact]
    public void Update_WhenLorasGiven_ShouldReplaceTheLoras()
    {
        // Arrange
        var oldLora = Lora.Create(new Id<Lora>(Guid.NewGuid().ToString()), "Old", "old");
        var newLora = Lora.Create(new Id<Lora>(Guid.NewGuid().ToString()), "New", "new");
        var conversation = Conversation.Create(
            new Id<Conversation>(Guid.NewGuid().ToString()),
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            loras: [oldLora]
        );

        // Act
        conversation.Update(
            conversation.Name,
            conversation.PersonaId,
            conversation.ModelConfigId,
            [],
            true,
            null,
            loras: [newLora]
        );

        // Assert
        conversation.Loras.ShouldBe([newLora]);
    }

    [Fact]
    public void Update_WhenToolSetIdGiven_ShouldReplaceTheToolSetId()
    {
        // Arrange
        var newToolSetId = DatabaseExtensions.CreateId<ToolSet>();
        var conversation = Conversation.Create(
            DatabaseExtensions.CreateId<Conversation>(),
            DatabaseExtensions.CreateId<Persona>(),
            DatabaseExtensions.CreateId<ModelConfig>(),
            [],
            [],
            toolSetId: DatabaseExtensions.CreateId<ToolSet>()
        );

        // Act
        conversation.Update(
            conversation.Name,
            conversation.PersonaId,
            conversation.ModelConfigId,
            [],
            true,
            null,
            toolSetId: newToolSetId
        );

        // Assert
        conversation.ToolSetId.ShouldBe(newToolSetId);
    }

    [Fact]
    public void Update_WhenToolSetIdOmitted_ShouldClearTheToolSetId()
    {
        // Arrange
        var conversation = Conversation.Create(
            DatabaseExtensions.CreateId<Conversation>(),
            DatabaseExtensions.CreateId<Persona>(),
            DatabaseExtensions.CreateId<ModelConfig>(),
            [],
            [],
            toolSetId: DatabaseExtensions.CreateId<ToolSet>()
        );

        // Act
        conversation.Update(
            conversation.Name,
            conversation.PersonaId,
            conversation.ModelConfigId,
            [],
            true,
            null
        );

        // Assert
        conversation.ToolSetId.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Update_WhenInvalidName_ShouldDefaultToNewConversation(string newName)
    {
        // Arrange
        var id = new Id<Conversation>(Guid.NewGuid().ToString());
        var conversation = Conversation.Create(
            id,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            []
        );

        // Act
        conversation.Update(
            newName,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            true,
            null
        );

        // Assert
        conversation.Name.ShouldBe("New Conversation");
    }

    [Fact]
    public void Update_WhenNameIsNull_ShouldKeepTheName()
    {
        // Arrange
        var conversation = Conversation.Create(
            new Id<Conversation>(Guid.NewGuid().ToString()),
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            "Generated name"
        );

        // Act
        conversation.Update(
            null,
            conversation.PersonaId,
            conversation.ModelConfigId,
            [],
            true,
            null
        );

        // Assert
        conversation.Name.ShouldBe("Generated name");
    }

    [Fact]
    public void Create_WhenNameMissing_ShouldUseTheFirstUserMessage()
    {
        // Arrange
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        List<Message> messages =
        [
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                "I am a helpful assistant.",
                Role.System,
                0
            ),
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                "  How do I\nlearn Rust?  ",
                Role.User,
                1
            ),
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                "Read the book.",
                Role.Assistant,
                2
            ),
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                "Which chapter?",
                Role.User,
                3
            ),
        ];

        // Act
        var conversation = Conversation.Create(
            conversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            messages,
            []
        );

        // Assert
        conversation.Name.ShouldBe("How do I learn Rust?");
    }

    [Fact]
    public void Create_WhenNameMissingAndTheFirstUserMessageIsLong_ShouldShortenIt()
    {
        // Arrange
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var opening = string.Join(' ', Enumerable.Repeat("word", 40));

        // Act
        var conversation = Conversation.Create(
            conversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [
                Message.Create(
                    DatabaseExtensions.CreateId<Message>(),
                    conversationId,
                    opening,
                    Role.User,
                    0
                ),
            ],
            []
        );

        // Assert
        conversation.Name.Length.ShouldBeLessThanOrEqualTo(ConversationName.MaxLength);
        conversation.Name.ShouldEndWith("word…");
    }

    [Fact]
    public void Create_WhenNameMissingAndTheUserSaidNothing_ShouldUseTheDefaultName()
    {
        // Arrange
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        List<Message> messages =
        [
            Message.Create(
                DatabaseExtensions.CreateId<Message>(),
                conversationId,
                "Hello!",
                Role.Assistant,
                0
            ),
        ];

        // Act
        var conversation = Conversation.Create(
            conversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            messages,
            []
        );

        // Assert
        conversation.Name.ShouldBe("New Conversation");
    }

    [Fact]
    public void ApplyGeneratedName_WhenNameIsUnchanged_ShouldSetTheName()
    {
        // Arrange
        var conversation = Conversation.Create(
            new Id<Conversation>(Guid.NewGuid().ToString()),
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            "How do I learn Rust?"
        );

        // Act
        var applied = conversation.ApplyGeneratedName("  Learning Rust ", "How do I learn Rust?");

        // Assert
        applied.ShouldBeTrue();
        conversation.Name.ShouldBe("Learning Rust");
    }

    [Fact]
    public void ApplyGeneratedName_WhenRenamedMeanwhile_ShouldKeepTheUsersName()
    {
        // Arrange
        var conversation = Conversation.Create(
            new Id<Conversation>(Guid.NewGuid().ToString()),
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            "My name"
        );

        // Act
        var applied = conversation.ApplyGeneratedName("Learning Rust", "How do I learn Rust?");

        // Assert
        applied.ShouldBeFalse();
        conversation.Name.ShouldBe("My name");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ApplyGeneratedName_WhenNameIsBlank_ShouldKeepTheCurrentName(string name)
    {
        // Arrange
        var conversation = Conversation.Create(
            new Id<Conversation>(Guid.NewGuid().ToString()),
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [],
            [],
            "My name"
        );

        // Act
        var applied = conversation.ApplyGeneratedName(name, "My name");

        // Assert
        applied.ShouldBeFalse();
        conversation.Name.ShouldBe("My name");
    }

    [Fact]
    public void AddMessage_WhenCalled_ShouldShowTheBranchTheMessageIsOn()
    {
        // Arrange
        var (conversation, hello, first, _) = CreateBranchedConversation();
        var followUp = NewMessage(conversation.Id, "More", first.Id);

        // Act
        conversation.AddMessage(followUp);

        // Assert
        conversation.ActiveMessageId.ShouldBe(followUp.Id);
        conversation.ActiveBranch().ShouldBe([hello, first, followUp]);
    }

    [Fact]
    public void ShowBranchOf_WhenTheMessageIsOnAnotherBranch_ShouldShowThatBranch()
    {
        // Arrange
        var (conversation, hello, first, _) = CreateBranchedConversation();

        // Act
        conversation.ShowBranchOf(first.Id);

        // Assert
        conversation.ActiveBranch().ShouldBe([hello, first]);
    }

    [Fact]
    public void ShowBranchOf_WhenTheMessageIsNotInTheConversation_ShouldThrowArgumentException()
    {
        // Arrange
        var (conversation, _, _, _) = CreateBranchedConversation();

        // Act & Assert
        Should.Throw<ArgumentException>(() =>
            conversation.ShowBranchOf(DatabaseExtensions.CreateId<Message>())
        );
    }

    [Fact]
    public void ActiveBranch_WhenNoMessageIsActive_ShouldEndAtTheLastMessage()
    {
        // Arrange
        var (_, hello, first, second) = CreateBranchedConversation();
        var conversation = Conversation.Create(
            hello.ConversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [hello, first, second],
            []
        );

        // Act
        var branch = conversation.ActiveBranch();

        // Assert
        branch.ShouldBe([hello, second]);
    }

    [Fact]
    public void Update_WhenOnlyTheActiveMessageIsGiven_ShouldSwitchBranchAndKeepTheMessages()
    {
        // Arrange
        var (conversation, hello, first, second) = CreateBranchedConversation();

        // Act
        conversation.Update(
            null,
            conversation.PersonaId,
            conversation.ModelConfigId,
            [],
            true,
            null,
            activeMessageId: first.Id
        );

        // Assert
        conversation.Messages.ShouldBe([hello, first, second]);
        conversation.ActiveMessageId.ShouldBe(first.Id);
    }

    [Fact]
    public void Update_WhenTheActiveMessageIsNotInTheConversation_ShouldThrowArgumentException()
    {
        // Arrange
        var (conversation, _, _, _) = CreateBranchedConversation();

        // Act & Assert
        Should.Throw<ArgumentException>(() =>
            conversation.Update(
                null,
                conversation.PersonaId,
                conversation.ModelConfigId,
                [],
                true,
                null,
                activeMessageId: DatabaseExtensions.CreateId<Message>()
            )
        );
    }

    [Fact]
    public void UpdateMessage_WhenCalled_ShouldChangeOnlyThatMessage()
    {
        // Arrange
        var (conversation, hello, first, second) = CreateBranchedConversation();

        // Act
        conversation.UpdateMessage(first.Id, "Corrected", null);

        // Assert
        conversation
            .Messages.Select(m => m.Content)
            .ShouldBe(["Hello", "Corrected", "Second reply"]);
        conversation.Messages.ShouldBe([hello, first, second]);
        conversation.ActiveMessageId.ShouldBe(second.Id);
    }

    [Fact]
    public void UpdateMessage_WhenTheMessageIsNotInTheConversation_ShouldThrowNotFoundException()
    {
        // Arrange
        var (conversation, _, _, _) = CreateBranchedConversation();

        // Act & Assert
        Should.Throw<NotFoundException>(() =>
            conversation.UpdateMessage(DatabaseExtensions.CreateId<Message>(), "Corrected", null)
        );
    }

    [Fact]
    public void DeleteMessage_WhenMessagesFollowIt_ShouldDeleteThemAndCloseTheGap()
    {
        // Arrange
        var (conversation, hello, first, second) = CreateBranchedConversation();
        var followUp = NewMessage(conversation.Id, "More", first.Id);
        var last = NewMessage(conversation.Id, "Even more", second.Id, 4);
        conversation.AddMessage(followUp);
        conversation.AddMessage(last);

        // Act
        conversation.DeleteMessage(first.Id, followUp.Id);

        // Assert
        conversation.Messages.ShouldBe([hello, second, last]);
        conversation.Messages.Select(m => m.SortOrder).ShouldBe([0, 1, 2]);
        conversation.ActiveMessageId.ShouldBe(last.Id);
    }

    [Fact]
    public void DeleteMessage_WhenItsBranchIsShown_ShouldShowTheMessageBeforeIt()
    {
        // Arrange
        var (conversation, hello, _, second) = CreateBranchedConversation();

        // Act
        conversation.DeleteMessage(second.Id, second.Id);

        // Assert
        conversation.ActiveMessageId.ShouldBe(hello.Id);
    }

    [Fact]
    public void DeleteMessage_WhenANewerMessageFollowsIt_ShouldThrowConflictExceptionAndDeleteNothing()
    {
        // Arrange
        var (conversation, hello, first, second) = CreateBranchedConversation();
        var unseen = NewMessage(conversation.Id, "Sent in another tab", second.Id);
        conversation.AddMessage(unseen);

        // Act
        Should.Throw<ConflictException>(() => conversation.DeleteMessage(second.Id, second.Id));

        // Assert
        conversation.Messages.ShouldBe([hello, first, second, unseen]);
    }

    [Fact]
    public void DeleteMessage_WhenItIsASummary_ShouldKeepWhatFollowsIt()
    {
        // Arrange
        var (conversation, hello, first, second) = CreateBranchedConversation();
        var summary = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversation.Id,
            "Summary",
            Role.Summary,
            3,
            parentId: second.Id
        );
        var followUp = NewMessage(conversation.Id, "More", summary.Id, 4);
        conversation.AddMessage(summary);
        conversation.AddMessage(followUp);

        // Act
        conversation.DeleteMessage(summary.Id, summary.Id);

        // Assert
        conversation.Messages.ShouldBe([hello, first, second, followUp]);
        conversation.ActiveBranch().ShouldBe([hello, second, followUp]);
    }

    private static (
        Conversation Conversation,
        Message Hello,
        Message First,
        Message Second
    ) CreateBranchedConversation()
    {
        var conversationId = new Id<Conversation>(Guid.NewGuid().ToString());
        var hello = NewMessage(conversationId, "Hello", null, 0);
        var first = NewMessage(conversationId, "First reply", hello.Id, 1);
        var second = NewMessage(conversationId, "Second reply", hello.Id, 2);
        var conversation = Conversation.Create(
            conversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            [hello, first, second],
            [],
            activeMessageId: second.Id
        );

        return (conversation, hello, first, second);
    }

    private static Message NewMessage(
        Id<Conversation> conversationId,
        string content,
        Id<Message>? parentId,
        int sortOrder = 3
    )
    {
        return Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            content,
            Role.User,
            sortOrder,
            parentId: parentId
        );
    }
}
