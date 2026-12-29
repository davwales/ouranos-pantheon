using Ardalis.GuardClauses;
using Marten;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.AddRecipe;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.AddRecipe.Schemas;
using Ouranos.Pantheon.Modules.Hestia.Shared.Database;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes.ValueTypes;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.ShoppingLists;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hestia.Tests.Features.ShoppingLists.AddRecipe;

public sealed class AddRecipeHandlerTests
{
    private readonly IHestiaMartenStore _store = Substitute.For<IHestiaMartenStore>();
    private readonly IDocumentSession _session = Substitute.For<IDocumentSession>();
    private readonly AddRecipeHandler _handler;

    public AddRecipeHandlerTests()
    {
        _session.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _store.LightweightSession().Returns(_session);
        _handler = new AddRecipeHandler(Substitute.For<ILogger<AddRecipeHandler>>(), _store);
    }

    private static Recipe BuildRecipe(Guid id)
    {
        return Recipe
            .Create(
                id,
                "Chocolate Cake",
                null,
                [new Step("Mix and bake.")],
                [new Ingredient(4m, "tablespoons", "granulated sugar")],
                "Best served warm."
            )
            .State;
    }

    private static AddRecipeInput Input(Guid id)
    {
        return new AddRecipeInput(new Id<Recipe>(id.ToString()));
    }

    [Fact]
    public async Task Handle_WhenRecipeNotInList_ShouldAdd()
    {
        // Arrange
        var recipeId = Guid.NewGuid();
        var recipe = BuildRecipe(recipeId);
        var list = new ShoppingList();

        _session
            .LoadAsync<Recipe>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Recipe?>(recipe));
        _session
            .LoadAsync<ShoppingList>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ShoppingList?>(list));

        // Act
        var result = await _handler.Handle(Input(recipeId), CancellationToken.None);

        // Assert
        result.Id.ShouldBe(new Id<Recipe>(recipeId.ToString()));
        list.RecipeIds.ShouldBe([new Id<Recipe>(recipeId.ToString())]);
        await _session.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenAddingRecipe_ShouldPruneCheckedItemsMatchingRecipeLines()
    {
        // Arrange
        var recipeId = Guid.NewGuid();
        var recipe = BuildRecipe(recipeId);
        var list = new ShoppingList
        {
            CheckedItemIds =
            [
                "recipe:granulated sugar|volume",
                "recipe:unrelated|g",
                ShoppingListNormalizer.ManualLineKey(Guid.NewGuid()),
            ],
        };

        _session
            .LoadAsync<Recipe>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Recipe?>(recipe));
        _session
            .LoadAsync<ShoppingList>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ShoppingList?>(list));

        // Act
        await _handler.Handle(Input(recipeId), CancellationToken.None);

        // Assert
        list.CheckedItemIds.ShouldNotContain("recipe:granulated sugar|volume");
        list.CheckedItemIds.ShouldContain("recipe:unrelated|g");
        list.CheckedItemIds.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Handle_WhenRecipeAlreadyInList_ShouldChangeNothing()
    {
        // Arrange
        var recipeId = Guid.NewGuid();
        var recipeIdValue = new Id<Recipe>(recipeId.ToString());
        var list = new ShoppingList
        {
            RecipeIds = [recipeIdValue],
            CheckedItemIds = ["recipe:granulated sugar|volume"],
        };

        _session
            .LoadAsync<Recipe>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Recipe?>(BuildRecipe(recipeId)));
        _session
            .LoadAsync<ShoppingList>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ShoppingList?>(list));

        // Act
        var result = await _handler.Handle(Input(recipeId), CancellationToken.None);

        // Assert
        result.Id.ShouldBe(recipeIdValue);
        list.RecipeIds.ShouldBe([recipeIdValue]);
        list.CheckedItemIds.ShouldBe(["recipe:granulated sugar|volume"]);
        await _session.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenListDoesNotExist_ShouldCreateAndAddRecipe()
    {
        // Arrange
        var recipeId = Guid.NewGuid();
        var recipe = BuildRecipe(recipeId);

        _session
            .LoadAsync<Recipe>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Recipe?>(recipe));
        _session
            .LoadAsync<ShoppingList>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ShoppingList?>(null));

        // Act
        await _handler.Handle(Input(recipeId), CancellationToken.None);

        // Assert
        _session.Received(1).Store(Arg.Is<ShoppingList[]>(lists => lists[0].RecipeIds.Count == 1));
        await _session.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRecipeNotFound_ShouldThrowNotFoundException()
    {
        // Arrange
        _session
            .LoadAsync<Recipe>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Recipe?>(null));

        // Act
        var add = async () => await _handler.Handle(Input(Guid.NewGuid()), CancellationToken.None);

        // Assert
        await add.ShouldThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Handle_WhenRecipeIdIsNotAGuid_ShouldThrowNotFoundException()
    {
        // Arrange
        var input = new AddRecipeInput(new Id<Recipe>("not-a-guid"));

        // Act
        var add = async () => await _handler.Handle(input, CancellationToken.None);

        // Assert
        await add.ShouldThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Handle_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // Arrange
        var ct = new CancellationToken(true);

        // Act
        var add = async () => await _handler.Handle(Input(Guid.NewGuid()), ct);

        // Assert
        await add.ShouldThrowAsync<OperationCanceledException>();
    }
}
