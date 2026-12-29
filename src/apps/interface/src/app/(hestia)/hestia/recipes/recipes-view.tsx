import { RecipeCard } from "./_components/recipe-card";
import type { ShoppingListRecipes } from "./_components/use-shopping-list-recipes";
import type { RecipeSummary } from "@/app/(hestia)/_api/hestia-types";

export type RecipesViewProps = {
  recipes: RecipeSummary[];
  shoppingList: Pick<ShoppingListRecipes, "isInList" | "isPending" | "toggle">;
};

export function RecipesView({
  recipes,
  shoppingList,
}: RecipesViewProps) {
  if (recipes.length === 0) {
    return (
      <div className="text-center text-muted-foreground">
        No recipes found. Add your first recipe!
      </div>
    );
  }

  return (
    <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
      {recipes.map((recipe) => (
        <RecipeCard
          key={recipe.id}
          recipe={recipe}
          isInList={shoppingList.isInList(recipe.id)}
          isPending={shoppingList.isPending(recipe.id)}
          onToggle={shoppingList.toggle}
        />
      ))}
    </div>
  );
}