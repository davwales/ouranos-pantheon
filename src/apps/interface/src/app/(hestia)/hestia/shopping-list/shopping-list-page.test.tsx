import { describe, it, expect, vi, beforeEach } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { hestiaApi } from "@/app/(hestia)/_api/hestia";
import type { ShoppingListResponse } from "@/app/(hestia)/_api/hestia-types";
import ShoppingListPage from "./page";

vi.mock("@/app/(hestia)/_api/hestia", () => ({
  hestiaApi: {
    getShoppingList: vi.fn(),
    updateCheckedItems: vi.fn(),
  },
}));

const emptyShoppingList: ShoppingListResponse = {
  recipeIds: [],
  recipes: [],
  consolidatedIngredients: [],
  manualItems: [],
  checkedItemIds: [],
};

describe("ShoppingListPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("renders the shopping list returned by the api", async () => {
    vi.mocked(hestiaApi.getShoppingList).mockResolvedValue({
      ...emptyShoppingList,
      manualItems: [{ id: "m1", text: "milk", category: null }],
    });

    render(<ShoppingListPage />);

    expect(await screen.findByText("milk")).toBeInTheDocument();
    expect(hestiaApi.getShoppingList).toHaveBeenCalledTimes(1);
  });

  it("renders the error banner and retries the request", async () => {
    vi.mocked(hestiaApi.getShoppingList).mockRejectedValueOnce(
      new Error("Gateway down"),
    );
    vi.mocked(hestiaApi.getShoppingList).mockResolvedValueOnce(
      emptyShoppingList,
    );

    render(<ShoppingListPage />);

    expect(await screen.findByText(/gateway down/i)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /retry/i }));

    await waitFor(() => {
      expect(hestiaApi.getShoppingList).toHaveBeenCalledTimes(2);
    });
    expect(await screen.findByText(/your shopping list is empty/i)).toBeInTheDocument();
  });

  it("keeps the list and the check when the connection drops while shopping", async () => {
    vi.mocked(hestiaApi.getShoppingList)
      .mockResolvedValueOnce({
        ...emptyShoppingList,
        manualItems: [{ id: "m1", text: "milk", category: null }],
      })
      .mockRejectedValue(new Error("Failed to fetch"));
    vi.mocked(hestiaApi.updateCheckedItems).mockRejectedValue(
      new Error("Failed to fetch"),
    );

    render(<ShoppingListPage />);

    fireEvent.click(await screen.findByRole("checkbox", { name: /milk/i }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Failed to fetch");
    await waitFor(() => {
      expect(hestiaApi.getShoppingList).toHaveBeenCalledTimes(2);
    });
    expect(screen.getByRole("checkbox", { name: /milk/i })).toBeChecked();
  });
});
