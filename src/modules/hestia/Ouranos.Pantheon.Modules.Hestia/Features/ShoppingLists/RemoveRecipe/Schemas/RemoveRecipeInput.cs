using Ouranos.Pantheon.Modules.Hestia.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Hestia.Features.ShoppingLists.RemoveRecipe.Schemas;

public sealed record RemoveRecipeInput(Id<Recipe> RecipeId);
