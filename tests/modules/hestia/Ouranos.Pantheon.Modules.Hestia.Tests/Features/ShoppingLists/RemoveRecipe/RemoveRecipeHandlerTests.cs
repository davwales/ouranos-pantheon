using Marten;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe.Schemas;
using Ouranos.Pantheon.Modules.Hestia.Shared.Database;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.ShoppingLists;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hestia.Tests.Features.ShoppingLists.RemoveRecipe;

public sealed class RemoveRecipeHandlerTests
{
    private readonly IHestiaMartenStore _store = Substitute.For<IHestiaMartenStore>();
    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly RemoveRecipeHandler _handler;

    public RemoveRecipeHandlerTests()
    {
        _session.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _store.LightweightSession().Returns(_session);
        _handler = new RemoveRecipeHandler(Substitute.For<ILogger<RemoveRecipeHandler>>(), _store);
    }

    [Fact]
    public async Task Handle_WhenRecipeInList_ShouldRemoveItAndKeepCheckedItems()
    {
        // Arrange
        var recipeId = new Id<Recipe>(Guid.NewGuid().ToString());
        var otherId = new Id<Recipe>(Guid.NewGuid().ToString());
        var list = new ShoppingList
        {
            RecipeIds = [recipeId, otherId],
            CheckedItemIds = ["recipe:granulated sugar|volume"],
        };
        ReturnList(list);

        // Act
        var result = await _handler.Handle(new RemoveRecipeInput(recipeId), CancellationToken.None);

        // Assert
        result.Id.ShouldBe(recipeId);
        list.RecipeIds.ShouldBe([otherId]);
        list.CheckedItemIds.ShouldBe(["recipe:granulated sugar|volume"]);
        await _session.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRecipeNotInList_ShouldChangeNothing()
    {
        // Arrange
        var otherId = new Id<Recipe>(Guid.NewGuid().ToString());
        var list = new ShoppingList { RecipeIds = [otherId] };
        ReturnList(list);

        // Act
        await _handler.Handle(
            new RemoveRecipeInput(new Id<Recipe>(Guid.NewGuid().ToString())),
            CancellationToken.None
        );

        // Assert
        list.RecipeIds.ShouldBe([otherId]);
        await _session.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenListDoesNotExist_ShouldChangeNothing()
    {
        // Arrange
        ReturnList(null);

        // Act
        await _handler.Handle(
            new RemoveRecipeInput(new Id<Recipe>(Guid.NewGuid().ToString())),
            CancellationToken.None
        );

        // Assert
        await _session.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var input = new RemoveRecipeInput(new Id<Recipe>(Guid.NewGuid().ToString()));

        // Act
        var remove = async () => await _handler.Handle(input, new CancellationToken(true));

        // Assert
        await remove.ShouldThrowAsync<OperationCanceledException>();
    }

    private void ReturnList(ShoppingList? list)
    {
        _session
            .LoadAsync<ShoppingList>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(list));
    }
}
