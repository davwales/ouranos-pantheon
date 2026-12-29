"use client";

import { hestiaApi } from "@/app/(hestia)/_api/hestia";
import { errorOf, useApi } from "@/hooks/use-api";
import { useState } from "react";

export type ShoppingListRecipes = {
  isInList: (recipeId: string) => boolean;
  /** True while it is unknown whether the recipe is on the list, or while that is changing. */
  isPending: (recipeId: string) => boolean;
  toggle: (recipeId: string) => Promise<void>;
  error: string | null;
};

/** Which recipes are on the shopping list, and adding or removing them. */
export function useShoppingListRecipes(): ShoppingListRecipes {
  const [list] = useApi(() => hestiaApi.getShoppingList(), []);
  const [changed, setChanged] = useState<ReadonlyMap<string, boolean>>(
    new Map(),
  );
  const [pendingIds, setPendingIds] = useState<ReadonlySet<string>>(new Set());
  const [changeError, setChangeError] = useState<string | null>(null);

  const isLoading = list.status === "loading" && !list.data;
  const loadError = errorOf(list)
    ? "The shopping list could not be loaded, so recipes already on it aren't marked."
    : null;

  const isInList = (recipeId: string) =>
    changed.get(recipeId) ?? list.data?.recipeIds.includes(recipeId) ?? false;

  const toggle = async (recipeId: string) => {
    const wasInList = isInList(recipeId);
    setChangeError(null);
    setPendingIds((prev) => new Set(prev).add(recipeId));
    try {
      await (wasInList
        ? hestiaApi.removeRecipeFromShoppingList(recipeId)
        : hestiaApi.addRecipeToShoppingList(recipeId));
      setChanged((prev) => new Map(prev).set(recipeId, !wasInList));
    } catch (err) {
      setChangeError(
        err instanceof Error ? err.message : "Failed to update shopping list",
      );
    } finally {
      setPendingIds((prev) => {
        const next = new Set(prev);
        next.delete(recipeId);
        return next;
      });
    }
  };

  return {
    isInList,
    isPending: (recipeId) => isLoading || pendingIds.has(recipeId),
    toggle,
    error: changeError ?? loadError,
  };
}
