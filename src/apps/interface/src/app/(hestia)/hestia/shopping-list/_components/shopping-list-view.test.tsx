import { describe, it, expect, vi, beforeEach, afterEach } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { hestiaApi } from "@/app/(hestia)/_api/hestia";
import type { ShoppingListResponse } from "@/app/(hestia)/_api/hestia-types";
import { ShoppingListView } from "./shopping-list-view";

vi.mock("@/app/(hestia)/_api/hestia", () => ({
  hestiaApi: {
    updateCheckedItems: vi.fn(),
    addManualItem: vi.fn(),
    deleteManualItem: vi.fn(),
    toggleRecipeInShoppingList: vi.fn(),
    clearCheckedItems: vi.fn(),
    setItemCategory: vi.fn(),
  },
}));

vi.mock("@/components/shared/responsive-dialog/responsive-dialog", () => ({
  ResponsiveDialog: ({
    children,
    open,
    trigger,
  }: {
    title: string;
    description: string;
    trigger: React.ReactNode;
    children: React.ReactNode;
    open?: boolean;
    onOpenChange?: (open: boolean) => void;
  }) => (
    <div data-testid="responsive-dialog" data-open={open ? "true" : "false"}>
      {trigger}
      {open ? <div data-testid="dialog-content">{children}</div> : null}
    </div>
  ),
}));

function mockShoppingList(
  overrides: Partial<ShoppingListResponse> = {},
): ShoppingListResponse {
  return {
    recipeIds: ["r1"],
    recipes: [{ id: "r1", title: "Pancakes" }],
    consolidatedIngredients: [
      { id: "line-1", name: "flour", unit: "cups", quantity: 2, category: null },
    ],
    manualItems: [{ id: "m1", text: "milk", category: null }],
    checkedItemIds: [],
    ...overrides,
  };
}

describe("ShoppingListView", () => {
  beforeEach(() => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    vi.clearAllMocks();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("renders ingredients and manual items", () => {
    render(<ShoppingListView data={mockShoppingList()} onReload={vi.fn()} />);

    expect(screen.getByText("2 cups flour")).toBeInTheDocument();
    expect(screen.getByText("milk")).toBeInTheDocument();
  });

  it("calls updateCheckedItems after debounce when a checkbox is toggled", async () => {
    vi.mocked(hestiaApi.updateCheckedItems).mockResolvedValue({
      checkedItemIds: ["line-1"],
    });

    render(<ShoppingListView data={mockShoppingList()} onReload={vi.fn()} />);

    fireEvent.click(screen.getAllByRole("checkbox")[0]);

    expect(hestiaApi.updateCheckedItems).not.toHaveBeenCalled();

    vi.advanceTimersByTime(400);

    await waitFor(() => {
      expect(hestiaApi.updateCheckedItems).toHaveBeenCalledWith({
        checkedItemIds: ["line-1"],
      });
    });
  });

  it("resets checked items to the server state when data reloads", () => {
    const { rerender } = render(
      <ShoppingListView data={mockShoppingList()} onReload={vi.fn()} />,
    );

    expect(screen.getAllByRole("checkbox")[0]).not.toBeChecked();

    rerender(
      <ShoppingListView
        data={mockShoppingList({ checkedItemIds: ["line-1"] })}
        onReload={vi.fn()}
      />,
    );

    expect(screen.getAllByRole("checkbox")[0]).toBeChecked();
  });

  it("drops a pending checked-items update when the list reloads", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.addManualItem).mockResolvedValue({ id: "m2", text: "eggs", category: null });

    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    fireEvent.click(screen.getAllByRole("checkbox")[0]);
    fireEvent.change(screen.getByPlaceholderText(/add an item/i), {
      target: { value: "eggs" },
    });
    fireEvent.click(screen.getByRole("button", { name: /add/i }));

    await waitFor(() => {
      expect(onReload).toHaveBeenCalled();
    });

    vi.advanceTimersByTime(400);

    expect(hestiaApi.updateCheckedItems).not.toHaveBeenCalled();
  });

  it("calls addManualItem and reloads when adding an item", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.addManualItem).mockResolvedValue({ id: "m2", text: "eggs", category: null });

    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    const input = screen.getByPlaceholderText(/add an item/i);
    fireEvent.change(input, { target: { value: "eggs" } });
    fireEvent.click(screen.getByRole("button", { name: /add/i }));

    await waitFor(() => {
      expect(hestiaApi.addManualItem).toHaveBeenCalledWith({ text: "eggs" });
    });

    expect(onReload).toHaveBeenCalled();
  });

  it("removes a recipe via the toggle endpoint and reloads", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.toggleRecipeInShoppingList).mockResolvedValue({
      recipeId: "r1",
      isInList: false,
    });

    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    fireEvent.click(screen.getByRole("button", { name: /remove pancakes/i }));

    await waitFor(() => {
      expect(hestiaApi.toggleRecipeInShoppingList).toHaveBeenCalledWith("r1");
    });

    expect(onReload).toHaveBeenCalled();
  });

  it("clears all recipes with sequential toggles and reloads", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.toggleRecipeInShoppingList).mockResolvedValue({
      recipeId: "r1",
      isInList: false,
    });

    render(
      <ShoppingListView
        data={mockShoppingList({
          recipes: [
            { id: "r1", title: "Pancakes" },
            { id: "r2", title: "Soup" },
          ],
        })}
        onReload={onReload}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: /clear all recipes/i }));
    fireEvent.click(await screen.findByRole("button", { name: /^confirm$/i }));

    await waitFor(() => {
      expect(hestiaApi.toggleRecipeInShoppingList).toHaveBeenNthCalledWith(
        1,
        "r1",
      );
      expect(hestiaApi.toggleRecipeInShoppingList).toHaveBeenNthCalledWith(
        2,
        "r2",
      );
    });

    expect(onReload).toHaveBeenCalled();
  });

  it("calls deleteManualItem and reloads when deleting a manual item", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.deleteManualItem).mockResolvedValue({ id: "m1" });

    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    fireEvent.click(screen.getByRole("button", { name: /delete milk/i }));

    await waitFor(() => {
      expect(hestiaApi.deleteManualItem).toHaveBeenCalledWith("m1");
    });

    expect(onReload).toHaveBeenCalled();
  });

  it("calls addManualItem and reloads, keeping the input text on failure", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.addManualItem).mockRejectedValue(
      new Error("Failed to add item"),
    );

    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    const input = screen.getByPlaceholderText(/add an item/i);
    fireEvent.change(input, { target: { value: "eggs" } });
    fireEvent.click(screen.getByRole("button", { name: /add/i }));

    await waitFor(() => {
      expect(screen.getByText(/failed to add item/i)).toBeInTheDocument();
    });

    expect(onReload).not.toHaveBeenCalled();
    expect(input).toHaveValue("eggs");
  });

  it("renders empty state when there are no items", () => {
    render(
      <ShoppingListView
        data={mockShoppingList({
          recipeIds: [],
          recipes: [],
          consolidatedIngredients: [],
          manualItems: [],
        })}
        onReload={vi.fn()}
      />,
    );

    expect(
      screen.getByText(/your shopping list is empty/i),
    ).toBeInTheDocument();
  });

  it("hides the recipes card when no recipes are in the list", () => {
    render(
      <ShoppingListView
        data={mockShoppingList({ recipeIds: [], recipes: [] })}
        onReload={vi.fn()}
      />,
    );

    expect(screen.queryByText("Pancakes")).not.toBeInTheDocument();
    expect(screen.getByText("2 cups flour")).toBeInTheDocument();
  });

  it("disables clear checked until something is checked", () => {
    render(<ShoppingListView data={mockShoppingList()} onReload={vi.fn()} />);

    expect(screen.getByRole("button", { name: "Clear checked" })).toBeDisabled();
  });

  it("sends a pending check before clearing checked items, then reloads", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.updateCheckedItems).mockResolvedValue({ checkedItemIds: ["manual:m1"] });
    vi.mocked(hestiaApi.clearCheckedItems).mockResolvedValue({
      removedManualItemIds: ["m1"],
      removedRecipeIds: [],
    });
    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    fireEvent.click(screen.getByRole("checkbox", { name: "milk" }));
    fireEvent.click(screen.getByRole("button", { name: "Clear checked" }));

    await waitFor(() => expect(hestiaApi.clearCheckedItems).toHaveBeenCalled());
    expect(hestiaApi.updateCheckedItems).toHaveBeenCalledWith({ checkedItemIds: ["manual:m1"] });
    expect(
      vi.mocked(hestiaApi.updateCheckedItems).mock.invocationCallOrder[0],
    ).toBeLessThan(vi.mocked(hestiaApi.clearCheckedItems).mock.invocationCallOrder[0]);
    expect(onReload).toHaveBeenCalled();
  });

  it("sets an item's category and reloads", async () => {
    const onReload = vi.fn();
    vi.mocked(hestiaApi.setItemCategory).mockResolvedValue({ name: "milk", category: "DairyAndEggs" });
    render(<ShoppingListView data={mockShoppingList()} onReload={onReload} />);

    fireEvent.keyDown(screen.getByRole("button", { name: "Set category for milk" }), { key: "Enter" });
    fireEvent.click(await screen.findByRole("menuitemradio", { name: "Dairy & Eggs" }));

    await waitFor(() =>
      expect(hestiaApi.setItemCategory).toHaveBeenCalledWith({ name: "milk", category: "DairyAndEggs" }),
    );
    expect(onReload).toHaveBeenCalled();
  });
});
