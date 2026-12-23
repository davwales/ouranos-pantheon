using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.UpdateMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.UpdateMessage;

public sealed class UpdateMessageHandlerTests
{
    private readonly ILogger<UpdateMessageHandler> _logger = Substitute.For<
        ILogger<UpdateMessageHandler>
    >();
    private readonly HermesDbContext _dbContext = DbContextExtensions.Mock<HermesDbContext>();
    private readonly UpdateMessageHandler _handler;

    public UpdateMessageHandlerTests()
    {
        _handler = new UpdateMessageHandler(_logger, _dbContext);
    }

    [Fact]
    public void Constructor_WhenADependencyIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new UpdateMessageHandler(null!, _dbContext));
        Should.Throw<ArgumentNullException>(() => new UpdateMessageHandler(_logger, null!));
    }

    [Fact]
    public async Task Handle_WhenHappyPath_ShouldSaveTheTextAndPartsAndKeepTheOtherMessages()
    {
        // Arrange
        var (conversation, question, reply) = await SeedAsync();
        var command = new UpdateMessageInput(
            conversation.Id,
            reply.Id,
            "Corrected",
            [new ReasoningMessagePartDto("Thinking"), new TextMessagePartDto("Corrected")]
        );

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Id.ShouldBe(reply.Id);
        _dbContext.ChangeTracker.Clear();
        var saved = await _dbContext
            .Messages.Include(m => m.Parts)
            .OrderBy(m => m.SortOrder)
            .ToListAsync();
        saved.Select(m => m.Id).ShouldBe([question.Id, reply.Id]);
        saved.Select(m => m.Content).ShouldBe(["Hi", "Corrected"]);
        var parts = saved[1].Parts.OrderBy(p => p.SortOrder).ToList();
        parts[0].ShouldBeOfType<ReasoningMessagePart>().Content.ShouldBe("Thinking");
        parts[1].ShouldBeOfType<TextMessagePart>().Content.ShouldBe("Corrected");
    }

    [Fact]
    public async Task Handle_WhenTheConversationOrMessageIsUnknown_ShouldThrowNotFoundException()
    {
        // Arrange
        var (conversation, _, reply) = await SeedAsync();
        var unknownConversation = new UpdateMessageInput(
            DatabaseExtensions.CreateId<Conversation>(),
            reply.Id,
            "Corrected"
        );
        var unknownMessage = new UpdateMessageInput(
            conversation.Id,
            DatabaseExtensions.CreateId<Message>(),
            "Corrected"
        );

        // Act & Assert
        await Should.ThrowAsync<NotFoundException>(() => _handler.Handle(unknownConversation));
        await Should.ThrowAsync<NotFoundException>(() => _handler.Handle(unknownMessage));
    }

    private async Task<(Conversation Conversation, Message Question, Message Reply)> SeedAsync()
    {
        var conversationId = DatabaseExtensions.CreateId<Conversation>();
        var question = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            "Hi",
            Role.User,
            0
        );
        var reply = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            "Hello",
            Role.Assistant,
            1,
            parentId: question.Id
        );
        var conversation = Conversation.Create(
            conversationId,
            DatabaseExtensions.CreateId<Persona>(),
            DatabaseExtensions.CreateId<ModelConfig>(),
            [question, reply],
            [],
            activeMessageId: reply.Id
        );
        await _dbContext.SeedData(conversation);
        _dbContext.ChangeTracker.Clear();
        return (conversation, question, reply);
    }
}
