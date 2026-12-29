import { describe, it, expect, vi } from "vitest";
import { fireEvent, render, screen } from "@testing-library/react";
import { RecipesView, type RecipesViewProps } from "./recipes-view";
import type { RecipeSummary } from "@/app/(hestia)/_api/hestia-types";

function buildRecipe(overrides: Partial<RecipeSummary> = {}): RecipeSummary {
  return {
    id: "r1",
    title: "Chocolate Chip Cookies",
    sourceUrl: null,
    createdAt: "2025-03-12T10:00:00Z",
    ingredientCount: 12,
    stepCount: 8,
    importStatus: "Imported",
    ...overrides,
  };
}

function buildShoppingList(
  overrides: Partial<RecipesViewProps["shoppingList"]> = {},
): RecipesViewProps["shoppingList"] {
  return {
    isInList: () => false,
    isPending: () => false,
    toggle: vi.fn(),
    ...overrides,
  };
}

describe("RecipesView", () => {
  it("renders recipe cards linking to detail pages when recipes are provided", () => {
    const recipes: RecipeSummary[] = [
      buildRecipe({ id: "1", title: "Chocolate Chip Cookies" }),
      buildRecipe({ id: "2", title: "Spaghetti Carbonara" }),
    ];

    render(
      <RecipesView
        recipes={recipes}
        shoppingList={buildShoppingList()}
      />,
    );

    expect(screen.getByText("Chocolate Chip Cookies")).toBeInTheDocument();
    expect(screen.getByText("Spaghetti Carbonara")).toBeInTheDocument();
    const links = screen.getAllByRole("link");
    expect(links).toHaveLength(2);
    expect(links[0]).toHaveAttribute("href", "/hestia/recipes/1");
    expect(links[1]).toHaveAttribute("href", "/hestia/recipes/2");
  });

  it("renders empty state when no recipes", () => {
    render(
      <RecipesView
        recipes={[]}
        shoppingList={buildShoppingList()}
      />,
    );

    expect(
      screen.getByText("No recipes found. Add your first recipe!"),
    ).toBeInTheDocument();
  });

  it("shows toggle buttons and toggles the recipe without navigating", () => {
    const toggle = vi.fn();
    const recipes: RecipeSummary[] = [
      buildRecipe({ id: "1", title: "Chocolate Chip Cookies" }),
    ];

    render(
      <RecipesView
        recipes={recipes}
        shoppingList={buildShoppingList({ isInList: (id) => id === "1", toggle })}
      />,
    );

    expect(
      screen.getByRole("button", { name: /in shopping list/i }),
    ).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button"));

    expect(toggle).toHaveBeenCalledWith("1");
  });
});