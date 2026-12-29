using Ardalis.GuardClauses;
using Microsoft.Extensions.Logging;
using Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe.Schemas;
using Ouranos.Pantheon.Modules.Hestia.Shared.Database;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.ShoppingLists;
using Ouranos.Pantheon.Modules.Shared.Contract.Application;
using Ouranos.Pantheon.Modules.Shared.Contract.Application.Common;

namespace Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe;

public sealed class RemoveRecipeHandler(
    ILogger<RemoveRecipeHandler> logger,
    IHestiaMartenStore store
) : IPantheonHandler<RemoveRecipeInput, IdResponse<Recipe>>
{
    private readonly ILogger<RemoveRecipeHandler> _logger = Guard.Against.Null(logger);
    private readonly IHestiaMartenStore _store = Guard.Against.Null(store);

    public async Task<IdResponse<Recipe>> Handle(
        RemoveRecipeInput command,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogTrace("Attempting to handle remove recipe command '{@command}'.", command);
        cancellationToken.ThrowIfCancellationRequested();

        using var session = _store.LightweightSession();
        var list = await session.LoadAsync<ShoppingList>(ShoppingList.FixedId, cancellationToken);

        if (list is null || !list.RecipeIds.Remove(command.RecipeId))
        {
            _logger.LogDebug("Recipe '{recipeId}' is not on the shopping list.", command.RecipeId);
            return new IdResponse<Recipe>(command.RecipeId);
        }

        session.Store(list);
        await session.SaveChangesAsync(cancellationToken);

        _logger.LogDebug(
            "Successfully removed recipe '{recipeId}' from the shopping list.",
            command.RecipeId
        );
        return new IdResponse<Recipe>(command.RecipeId);
    }
}
