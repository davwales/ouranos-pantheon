using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.DeleteMessage.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.DeleteMessage;

public sealed class DeleteMessageHandlerTests
{
    private readonly ILogger<DeleteMessageHandler> _logger = Substitute.For<
        ILogger<DeleteMessageHandler>
    >();
    private readonly HermesDbContext _dbContext = DbContextExtensions.Mock<HermesDbContext>();
    private readonly DeleteMessageHandler _handler;

    public DeleteMessageHandlerTests()
    {
        _handler = new DeleteMessageHandler(_logger, _dbContext);
    }

    [Fact]
    public void Constructor_WhenADependencyIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() => new DeleteMessageHandler(null!, _dbContext));
        Should.Throw<ArgumentNullException>(() => new DeleteMessageHandler(_logger, null!));
    }

    [Fact]
    public async Task Handle_WhenHappyPath_ShouldDeleteTheMessage()
    {
        // Arrange
        var (conversation, question, reply) = await SeedAsync();
        var command = new DeleteMessageInput(conversation.Id, reply.Id, reply.Id);

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.Id.ShouldBe(reply.Id);
        _dbContext.ChangeTracker.Clear();
        (await _dbContext.Messages.SingleAsync()).Id.ShouldBe(question.Id);
        (await _dbContext.Conversations.SingleAsync()).ActiveMessageId.ShouldBe(question.Id);
    }

    [Fact]
    public async Task Handle_WhenTheClientHasNotSeenTheLastMessage_ShouldThrowConflictException()
    {
        // Arrange
        var (conversation, question, _) = await SeedAsync();
        var command = new DeleteMessageInput(conversation.Id, question.Id, question.Id);

        // Act
        await Should.ThrowAsync<ConflictException>(() => _handler.Handle(command));

        // Assert
        (await _dbContext.Messages.CountAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task Handle_WhenTheConversationOrMessageIsUnknown_ShouldThrowNotFoundException()
    {
        // Arrange
        var (conversation, _, reply) = await SeedAsync();
        var unknownConversation = new DeleteMessageInput(
            DatabaseExtensions.CreateId<Conversation>(),
            reply.Id,
            reply.Id
        );
        var unknownMessage = new DeleteMessageInput(
            conversation.Id,
            DatabaseExtensions.CreateId<Message>(),
            reply.Id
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
