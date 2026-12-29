using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.AddRecipe.Schemas;
using Ouranos.Pantheon.Modules.Hestia.Shared.Database;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.ShoppingLists;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;
using Ouranos.Pantheon.Modules.Shared.Contract.Extensions;

namespace Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.AddRecipe;

public sealed class AddRecipeHandler(ILogger<AddRecipeHandler> logger, IHestiaMartenStore store)
    : IPantheonHandler<AddRecipeInput, IdResponse<Recipe>>
{
    private readonly ILogger<AddRecipeHandler> _logger = Guard.Against.Null(logger);
    private readonly IHestiaMartenStore _store = Guard.Against.Null(store);

    public async Task<IdResponse<Recipe>> Handle(
        AddRecipeInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle add recipe command '{@command}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        if (!command.RecipeId.TryGetStreamId(out var streamId))
        {
            Guard.Against.NotFound(command.RecipeId, (Recipe?)null);
        }

        using var session = _store.LightweightSession();
        var recipe = await session.LoadAsync<Recipe>(streamId, cancellationToken);
        Guard.Against.NotFound(command.RecipeId, recipe);

        var list = await session.LoadAsync<ShoppingList>(ShoppingList.FixedId, cancellationToken)
            ?? new ShoppingList();

        if (list.RecipeIds.Contains(command.RecipeId))
        {
            _logger.LogDebug(
                "Recipe '{recipeId}' is already on the shopping list.",
                command.RecipeId
            );
            return new IdResponse<Recipe>(command.RecipeId);
        }

        list.RecipeIds.Add(command.RecipeId);
        list.CheckedItemIds = PruneCheckedItemIdsForRecipe(list.CheckedItemIds, recipe);

        session.Store(list);
        await session.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(
            "Successfully added recipe '{recipeId}' to the shopping list.",
            command.RecipeId
        );
        return new IdResponse<Recipe>(command.RecipeId);
    }

    private static List<string> PruneCheckedItemIdsForRecipe(
        List<string> checkedItemIds,
        Recipe recipe
    )
    {
        // why: line keys are deterministic, so re-adding a recipe would resurrect
        // previously checked lines; a recipe entering the list always starts its
        // ingredients unchecked.
        var recipeLineKeys = ShoppingListConsolidator.LineIds(recipe);

        return [.. checkedItemIds.Where(id => !recipeLineKeys.Contains(id))];
    }
}
