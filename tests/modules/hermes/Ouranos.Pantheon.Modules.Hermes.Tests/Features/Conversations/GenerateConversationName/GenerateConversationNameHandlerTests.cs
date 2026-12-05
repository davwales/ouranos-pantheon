using System.ClientModel;
using Ardalis.GuardClauses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName;
using Ouranos.Pantheon.Modules.Hermes.Features.Conversations.GenerateConversationName.Schemas;
using Ouranos.Pantheon.Modules.Hermes.Shared;
using Ouranos.Pantheon.Modules.Hermes.Shared.Database;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Conversations;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Models;
using Ouranos.Pantheon.Modules.Hermes.Shared.Domain.Personas;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning;
using Ouranos.Pantheon.Modules.Shared.Contract.Infra.OuranosMachineLearning.Dtos;
using Ouranos.Pantheon.Tests.Utils.Extensions;
using DbContextExtensions = Ouranos.Pantheon.Tests.Utils.Extensions.DbContextExtensions;

namespace Ouranos.Pantheon.Modules.Hermes.Tests.Features.Conversations.GenerateConversationName;

public sealed class GenerateConversationNameHandlerTests
{
    private readonly ILogger<GenerateConversationNameHandler> _logger = Substitute.For<
        ILogger<GenerateConversationNameHandler>
    >();
    private readonly string _databaseName = Guid.NewGuid().ToString();
    private readonly HermesDbContext _dbContext;
    private readonly IOuranosMachineLearningClient _mlClient =
        Substitute.For<IOuranosMachineLearningClient>();
    private readonly IOptions<HermesOptions> _options = Options.Create(new HermesOptions());
    private readonly GenerateConversationNameHandler _handler;
    private string? _sentPrompt;

    public GenerateConversationNameHandlerTests()
    {
        _dbContext = DbContextExtensions.Mock<HermesDbContext>(_databaseName);
        _handler = new GenerateConversationNameHandler(_logger, _dbContext, _mlClient, _options);
    }

    [Fact]
    public void Constructor_WhenLoggerIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new GenerateConversationNameHandler(null!, _dbContext, _mlClient, _options)
        );
    }

    [Fact]
    public void Constructor_WhenDbContextIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new GenerateConversationNameHandler(_logger, null!, _mlClient, _options)
        );
    }

    [Fact]
    public void Constructor_WhenMlClientIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new GenerateConversationNameHandler(_logger, _dbContext, null!, _options)
        );
    }

    [Fact]
    public void Constructor_WhenOptionsIsNull_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        Should.Throw<ArgumentNullException>(() =>
            new GenerateConversationNameHandler(_logger, _dbContext, _mlClient, null!)
        );
    }

    [Fact]
    public async Task Handle_WhenModelReturnsAName_ShouldSaveAndReturnIt()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelReturns("Learning Rust");

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.ShouldBe(
            new GenerateConversationNameResponse(conversation.Id, "Learning Rust", true)
        );
        _dbContext.ChangeTracker.Clear();
        (await _dbContext.Conversations.FindAsync(conversation.Id))
            .ShouldNotBeNull()
            .Name.ShouldBe("Learning Rust");
    }

    [Theory]
    [InlineData("  \"Learning Rust\"  ", "Learning Rust")]
    [InlineData("**Learning Rust**", "Learning Rust")]
    [InlineData("Learning Rust.", "Learning Rust")]
    [InlineData("\n“Learning Rust”\nThis title names the topic.", "Learning Rust")]
    public async Task Handle_WhenModelDecoratesTheName_ShouldKeepOnlyTheTitle(
        string reply,
        string expected
    )
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelReturns(reply);

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.Name.ShouldBe(expected);
    }

    [Fact]
    public async Task Handle_WhenModelReturnsALongName_ShouldShortenIt()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelReturns(string.Join(' ', Enumerable.Repeat("word", 40)));

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.IsGenerated.ShouldBeTrue();
        result.Name.Length.ShouldBeLessThanOrEqualTo(ConversationName.MaxLength);
    }

    [Fact]
    public async Task Handle_WhenCalled_ShouldSendTheShownBranchAsOneQuotedExcerpt()
    {
        // Arrange
        var conversation = await SeedConversationAsync(
            ("Stay in character.", Role.System),
            ("How do I learn Rust?", Role.User),
            ("  Read the book.  ", Role.Assistant)
        );
        ModelReturns("Learning Rust");

        // Act
        await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        _sentPrompt
            .ShouldNotBeNull()
            .ShouldBe(
                """
                <conversation>
                User: How do I learn Rust?

                Assistant: Read the book.
                </conversation>

                Title for this conversation:
                """
            );
        await _mlClient
            .Received(1)
            .GenerateResponseAsync(
                ModelDefaults.ModelName,
                HermesOptions.DefaultConversationNameSystemPrompt,
                Arg.Is<IReadOnlyList<ResponseInputItemDto>>(input => input.Count == 1),
                null,
                HermesOptions.DefaultConversationNameMaxTokens,
                ReasoningEffort.None,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WhenTheConversationIsLong_ShouldSendOnlyItsOpeningWithinTheBudget()
    {
        // Arrange
        const int budget = 200;
        var handler = new GenerateConversationNameHandler(
            _logger,
            _dbContext,
            _mlClient,
            Options.Create(new HermesOptions() with { ConversationNameMaxInputCharacters = budget })
        );
        var conversation = await SeedConversationAsync(
            (new string('a', 500), Role.User),
            (new string('b', 500), Role.Assistant),
            ("Never sent", Role.User)
        );
        ModelReturns("Letters");

        // Act
        await handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        var prompt = _sentPrompt.ShouldNotBeNull();
        prompt.ShouldContain($"User: {new string('a', 99)}…");
        prompt.ShouldContain("Assistant: bbb");
        prompt.ShouldNotContain("Never sent");
        prompt.Count(c => c is 'a' or 'b').ShouldBeLessThanOrEqualTo(budget);
    }

    [Fact]
    public async Task Handle_WhenTheShownBranchIsNotTheLatest_ShouldNameTheShownBranch()
    {
        // Arrange
        var conversationId = DatabaseExtensions.CreateId<Conversation>();
        var question = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            "How do I learn Rust?",
            Role.User,
            0
        );
        var shown = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            "Read the book.",
            Role.Assistant,
            1,
            parentId: question.Id
        );
        var hidden = Message.Create(
            DatabaseExtensions.CreateId<Message>(),
            conversationId,
            "Watch videos.",
            Role.Assistant,
            2,
            parentId: question.Id
        );
        await _dbContext.SeedData(
            Conversation.Create(
                conversationId,
                new Id<Persona>(Guid.NewGuid().ToString()),
                new Id<ModelConfig>(Guid.NewGuid().ToString()),
                [question, shown, hidden],
                [],
                activeMessageId: shown.Id
            )
        );
        ModelReturns("Learning Rust");

        // Act
        await _handler.Handle(new GenerateConversationNameInput(conversationId));

        // Assert
        var prompt = _sentPrompt.ShouldNotBeNull();
        prompt.ShouldContain("Read the book.");
        prompt.ShouldNotContain("Watch videos.");
    }

    [Fact]
    public async Task Handle_WhenThereIsNothingToName_ShouldKeepTheNameWithoutAskingTheModel()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("Stay in character.", Role.System));

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.ShouldBe(
            new GenerateConversationNameResponse(conversation.Id, "New Conversation", false)
        );
        await _mlClient
            .DidNotReceiveWithAnyArgs()
            .GenerateResponseAsync(default!, default!, default!);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n ")]
    [InlineData("\"\"")]
    public async Task Handle_WhenModelReturnsNoName_ShouldKeepTheCurrentName(string reply)
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelReturns(reply);

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.ShouldBe(
            new GenerateConversationNameResponse(conversation.Id, "How do I learn Rust?", false)
        );
    }

    [Theory]
    [MemberData(nameof(ModelFailures))]
    public async Task Handle_WhenTheModelFails_ShouldKeepTheCurrentName(Exception failure)
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelThrows(failure);

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.ShouldBe(
            new GenerateConversationNameResponse(conversation.Id, "How do I learn Rust?", false)
        );
    }

    public static TheoryData<Exception> ModelFailures()
    {
        return new TheoryData<Exception>
        {
            new HttpRequestException("Connection refused"),
            new ClientResultException("model not found"),
            new TaskCanceledException("The request timed out."),
        };
    }

    [Fact]
    public async Task Handle_WhenTheModelFailsUnexpectedly_ShouldThrow()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        ModelThrows(new InvalidOperationException("Unexpected"));

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() =>
            _handler.Handle(new GenerateConversationNameInput(conversation.Id))
        );
    }

    [Fact]
    public async Task Handle_WhenRenamedWhileGenerating_ShouldKeepTheUsersName()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        _mlClient
            .GenerateResponseAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ResponseInputItemDto>>(),
                Arg.Any<float?>(),
                Arg.Any<int?>(),
                Arg.Any<ReasoningEffort?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                await RenameElsewhereAsync(conversation.Id, "My name");
                return new GeneratedResponse("Learning Rust", null);
            });

        // Act
        var result = await _handler.Handle(new GenerateConversationNameInput(conversation.Id));

        // Assert
        result.ShouldBe(new GenerateConversationNameResponse(conversation.Id, "My name", false));
    }

    [Fact]
    public async Task Handle_WhenConversationDoesNotExist_ShouldThrowNotFoundException()
    {
        // Arrange
        var input = new GenerateConversationNameInput(DatabaseExtensions.CreateId<Conversation>());

        // Act & Assert
        await Should.ThrowAsync<NotFoundException>(() => _handler.Handle(input));
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var conversation = await SeedConversationAsync(("How do I learn Rust?", Role.User));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        // Act & Assert
        await Should.ThrowAsync<OperationCanceledException>(() =>
            _handler.Handle(new GenerateConversationNameInput(conversation.Id), cts.Token)
        );
    }

    /// <summary>
    /// Renames through a second context on the same store, as another request would.
    /// </summary>
    private async Task RenameElsewhereAsync(Id<Conversation> conversationId, string name)
    {
        await using var other = DbContextExtensions.Mock<HermesDbContext>(_databaseName);
        var conversation = await other.Conversations.FirstAsync(c => c.Id == conversationId);
        conversation.Update(
            name,
            conversation.PersonaId,
            conversation.ModelConfigId,
            null,
            [],
            conversation.IsPublic,
            conversation.FolderId
        );
        await other.SaveChangesAsync();
    }

    private async Task<Conversation> SeedConversationAsync(
        params (string Content, Role Role)[] messages
    )
    {
        var conversationId = DatabaseExtensions.CreateId<Conversation>();
        List<Message> branch = [];
        foreach (var (content, role) in messages)
        {
            branch.Add(
                Message.Create(
                    DatabaseExtensions.CreateId<Message>(),
                    conversationId,
                    content,
                    role,
                    branch.Count,
                    parentId: branch.LastOrDefault()?.Id
                )
            );
        }

        var conversation = Conversation.Create(
            conversationId,
            new Id<Persona>(Guid.NewGuid().ToString()),
            new Id<ModelConfig>(Guid.NewGuid().ToString()),
            branch,
            [],
            activeMessageId: branch[^1].Id
        );
        await _dbContext.SeedData(conversation);

        return conversation;
    }

    private void ModelReturns(string content)
    {
        _mlClient
            .GenerateResponseAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Do<IReadOnlyList<ResponseInputItemDto>>(input =>
                    _sentPrompt = input.OfType<MessageInputItemDto>().Single().Message.Content
                ),
                Arg.Any<float?>(),
                Arg.Any<int?>(),
                Arg.Any<ReasoningEffort?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new GeneratedResponse(content, null));
    }

    private void ModelThrows(Exception failure)
    {
        _mlClient
            .GenerateResponseAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<ResponseInputItemDto>>(),
                Arg.Any<float?>(),
                Arg.Any<int?>(),
                Arg.Any<ReasoningEffort?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns<GeneratedResponse>(_ => throw failure);
    }
}
