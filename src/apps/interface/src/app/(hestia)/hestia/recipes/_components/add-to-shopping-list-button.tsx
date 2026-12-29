"use client";

import { Button } from "@/components/ui/button";
import { Check, ListPlus, Loader2 } from "lucide-react";
import type { RecipeImportStatus } from "@/app/(hestia)/_api/hestia-types";

export function isShoppingListActionDisabled(
  importStatus: RecipeImportStatus,
): boolean {
  return importStatus === "Importing" || importStatus === "Failed";
}

export type AddToShoppingListButtonProps = {
  recipeId: string;
  isInList: boolean;
  onToggle: (recipeId: string) => void;
  disabled?: boolean;
  isPending?: boolean;
};

export function AddToShoppingListButton({
  recipeId,
  isInList,
  onToggle,
  disabled,
  isPending = false,
}: AddToShoppingListButtonProps) {
  return (
    <Button
      variant={isInList ? "secondary" : "outline"}
      size="sm"
      onClick={() => onToggle(recipeId)}
      disabled={disabled || isPending}
      aria-busy={isPending}
    >
      {isPending ? (
        <Loader2 className="size-4 animate-spin" />
      ) : isInList ? (
        <Check className="size-4" />
      ) : (
        <ListPlus className="size-4" />
      )}
      {isInList ? "In Shopping List" : "Add to Shopping List"}
    </Button>
  );
}
