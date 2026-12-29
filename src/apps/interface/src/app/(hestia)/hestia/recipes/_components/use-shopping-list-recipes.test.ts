import { hestiaApi } from "@/app/(hestia)/_api/hestia";
import { ApiError } from "@/lib/api-client";
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { useShoppingListRecipes } from "./use-shopping-list-recipes";

vi.mock("@/app/(hestia)/_api/hestia", () => ({
  hestiaApi: {
    getShoppingList: vi.fn(),
    addRecipeToShoppingList: vi.fn(),
    removeRecipeFromShoppingList: vi.fn(),
  },
}));

function mockList(recipeIds: string[]) {
  vi.mocked(hestiaApi.getShoppingList).mockResolvedValue({
    recipeIds,
    recipes: [],
    consolidatedIngredients: [],
    manualItems: [],
    checkedItemIds: [],
  });
}

async function renderLoaded() {
  const hook = renderHook(() => useShoppingListRecipes());
  await waitFor(() => expect(hook.result.current.isPending("r1")).toBe(false));
  return hook.result;
}

describe("useShoppingListRecipes", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.mocked(hestiaApi.addRecipeToShoppingList).mockResolvedValue({ id: "r1" });
    vi.mocked(hestiaApi.removeRecipeFromShoppingList).mockResolvedValue({
      id: "r1",
    });
  });

  it("is pending until the list has loaded", async () => {
    mockList(["r1"]);

    const { result } = renderHook(() => useShoppingListRecipes());

    expect(result.current.isPending("r1")).toBe(true);
    await waitFor(() => expect(result.current.isPending("r1")).toBe(false));
    expect(result.current.isInList("r1")).toBe(true);
  });

  it("only adds the recipe when it is toggled twice before the first request ends", async () => {
    mockList([]);
    const result = await renderLoaded();

    await act(async () => {
      const { toggle } = result.current;
      await Promise.all([toggle("r1"), toggle("r1")]);
    });

    expect(result.current.isInList("r1")).toBe(true);
    expect(hestiaApi.removeRecipeFromShoppingList).not.toHaveBeenCalled();
  });

  it("removes a recipe that is on the list", async () => {
    mockList(["r1"]);
    const result = await renderLoaded();

    await act(() => result.current.toggle("r1"));

    expect(result.current.isInList("r1")).toBe(false);
    expect(hestiaApi.removeRecipeFromShoppingList).toHaveBeenCalledWith("r1");
  });

  it("keeps the old state and reports the error when a change fails", async () => {
    mockList([]);
    vi.mocked(hestiaApi.addRecipeToShoppingList).mockRejectedValue(
      new ApiError(500, "Failed to update list"),
    );
    const result = await renderLoaded();

    await act(() => result.current.toggle("r1"));

    expect(result.current.isInList("r1")).toBe(false);
    expect(result.current.isPending("r1")).toBe(false);
    expect(result.current.error).toBe("Failed to update list");
  });

  it("says so when the list fails to load, and never removes a recipe then", async () => {
    vi.mocked(hestiaApi.getShoppingList).mockRejectedValue(
      new ApiError(500, "Database unavailable"),
    );
    const result = await renderLoaded();

    expect(result.current.error).toMatch(/could not be loaded/);
    await act(() => result.current.toggle("r1"));

    expect(hestiaApi.addRecipeToShoppingList).toHaveBeenCalledWith("r1");
    expect(hestiaApi.removeRecipeFromShoppingList).not.toHaveBeenCalled();
  });
});
