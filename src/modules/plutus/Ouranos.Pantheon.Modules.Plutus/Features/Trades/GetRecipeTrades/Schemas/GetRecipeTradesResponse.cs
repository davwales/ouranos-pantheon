using Ouranos.Pantheon.Modules.Plutus.Shared.Domain.Recipes;
using Ouranos.Pantheon.Modules.Shared.Contract.Domain;

namespace Ouranos.Pantheon.Modules.Plutus.Features.Trades.GetRecipeTrades.Schemas;

/// <param name="LatestMargin">After sales tax on the outputs, unlike the sell price.</param>
/// <param name="AverageMargin">After sales tax on the outputs, unlike the sell price.</param>
public sealed record GetRecipeTradesResponse(
    Id<Recipe> RecipeId,
    string RecipeName,
    decimal LatestBuyPrice,
    decimal LatestSellPrice,
    decimal LatestMargin,
    decimal AverageBuyPrice,
    decimal AverageSellPrice,
    decimal AverageMargin
);
