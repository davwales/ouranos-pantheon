import { describe, it, expect, vi, beforeEach } from "vitest";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import {
  NavBarActionsProvider,
  useNavBarActions,
} from "@/components/shared/nav-bar-actions-context";
import { ApiError } from "@/lib/api-client";
import { hestiaApi } from "@/app/(hestia)/_api/hestia";
import type { Recipe } from "@/app/(hestia)/_api/hestia-types";
import RecipeDetailPage from "./page";

vi.mock("next/navigation", () => ({
  useParams: () => ({ recipeId: "test-recipe-1" }),
}));

vi.mock("@/app/(hestia)/_api/hestia", () => ({
  KITCHEN_ASSISTANT_ENDPOINT: "/api/hestia/recipes/assistant/completions/stream",
  hestiaApi: {
    getRecipe: vi.fn(),
    updateRecipe: vi.fn(),
    getRecipeHistory: vi.fn().mockResolvedValue({
      recipeId: "test-recipe-1",
      events: [],
    }),
    revertRecipe: vi.fn(),
    reimportRecipe: vi.fn(),
    getShoppingList: vi.fn().mockResolvedValue({
      recipeIds: [],
      recipes: [],
      consolidatedIngredients: [],
      manualItems: [],
      checkedItemIds: [],
    }),
    toggleRecipeInShoppingList: vi.fn(),
  },
}));

vi.mock("@/components/shared/responsive-dialog/responsive-dialog", () => ({
  ResponsiveDialog: ({
    children,
    open,
  }: {
    title: string;
    description: string;
    trigger: React.ReactNode;
    children: React.ReactNode;
    open?: boolean;
    onOpenChange?: (open: boolean) => void;
  }) => (
    <div data-testid="responsive-dialog" data-open={open ? "true" : "false"}>
      {open ? <div data-testid="dialog-content">{children}</div> : null}
    </div>
  ),
}));

function NavBarActionsOutlet() {
  const { actions } = useNavBarActions();
  return <div data-testid="nav-bar-actions">{actions}</div>;
}

function renderWithNavBar() {
  return render(
    <NavBarActionsProvider>
      <NavBarActionsOutlet />
      <RecipeDetailPage />
    </NavBarActionsProvider>,
  );
}

function mockRecipe(overrides: Partial<Recipe> = {}): Recipe {
  return {
    id: "test-recipe-1",
    title: "Chocolate Cake",
    sourceUrl: "https://example.com/cake",
    steps: [{ text: "Mix and bake for 30 minutes." }],
    ingredients: [
      { quantity: 4, unit: "tablespoons", name: "granulated sugar", isOptional: false },
      { quantity: 1, unit: "tablespoon", name: "ground cinnamon", isOptional: false },
    ],
    notes: "Best served warm.",
    createdAt: "2025-01-01T00:00:00.000Z",
    importStatus: "None",
    importFailureReason: null,
    details: null,
    ...overrides,
  };
}

describe("RecipeDetailPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("renders recipe title, ingredients, instructions, and notes when loaded", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    render(<RecipeDetailPage />);

    expect(await screen.findByText("Chocolate Cake")).toBeInTheDocument();
    expect(screen.getByText("granulated sugar")).toBeInTheDocument();
    expect(
      screen.getByText("Mix and bake for 30 minutes."),
    ).toBeInTheDocument();
    expect(screen.getByText("Best served warm.")).toBeInTheDocument();
  });

  it("scales ingredient quantities from the page without refetching", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    render(<RecipeDetailPage />);

    expect(await screen.findByText("4")).toBeInTheDocument();
    expect(screen.getByText("tablespoons")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: /increase scale/i }));

    expect(await screen.findByText("6")).toBeInTheDocument();
    expect(hestiaApi.getRecipe).toHaveBeenCalledTimes(1);
  });

  it("renders NotFoundCard when API errors", async () => {
    vi.mocked(hestiaApi.getRecipe).mockRejectedValueOnce(
      new ApiError(404, "Not found"),
    );

    render(<RecipeDetailPage />);

    expect(await screen.findByText("Recipe not found")).toBeInTheDocument();
    expect(
      screen.getByRole("link", { name: /back to recipes/i }),
    ).toBeInTheDocument();
  });

  it("toggles edit mode and shows the pre-filled edit form when Edit button clicked", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(screen.getByRole("button", { name: /^edit$/i }));

    await waitFor(() => {
      expect(screen.getByLabelText(/title/i)).toHaveValue("Chocolate Cake");
    });

    expect(
      screen.getByLabelText(/name for ingredient 1/i),
    ).toHaveValue("granulated sugar");
    expect(screen.getByRole("button", { name: /^save$/i })).toBeInTheDocument();
  });

  it("keeps an unsaved edit when reimporting is declined", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    const confirm = vi.spyOn(window, "confirm").mockReturnValueOnce(false);

    render(<RecipeDetailPage />);
    await screen.findByText("Chocolate Cake");
    fireEvent.click(screen.getByRole("button", { name: /^edit$/i }));
    fireEvent.change(await screen.findByLabelText(/title/i), {
      target: { value: "Carrot Cake" },
    });

    fireEvent.click(screen.getByRole("button", { name: /reimport/i }));

    expect(confirm).toHaveBeenCalledTimes(1);
    expect(hestiaApi.reimportRecipe).not.toHaveBeenCalled();
    expect(screen.getByLabelText(/title/i)).toHaveValue("Carrot Cake");
  });

  it("does not fetch version history until the dialog is opened", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    expect(hestiaApi.getRecipeHistory).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: /version history/i }));

    await waitFor(() => {
      expect(hestiaApi.getRecipeHistory).toHaveBeenCalledTimes(1);
    });
  });

  it("opens Version History dialog when button clicked", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(screen.getByRole("button", { name: /version history/i }));

    await waitFor(() => {
      expect(screen.getByTestId("dialog-content")).toBeInTheDocument();
      expect(
        screen.getByText(/no version history yet/i),
      ).toBeInTheDocument();
    });
  });

  it("offers the kitchen assistant in the nav bar for an imported recipe", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());

    renderWithNavBar();
    fireEvent.click(
      await screen.findByRole("button", { name: "Open Kitchen Assistant" }),
    );

    expect(await screen.findByText("Kitchen Assistant", { selector: "h2" })).toBeInTheDocument();
  });

  it("does not offer the kitchen assistant while the recipe is importing", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(
      mockRecipe({ importStatus: "Importing" }),
    );

    renderWithNavBar();

    expect(await screen.findByText("Importing recipe...")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Open Kitchen Assistant" }),
    ).not.toBeInTheDocument();
  });

  it("renders the importing view while the recipe is being imported", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(
      mockRecipe({ importStatus: "Importing" }),
    );

    render(<RecipeDetailPage />);

    expect(await screen.findByText("Importing recipe...")).toBeInTheDocument();
    expect(screen.queryByText("granulated sugar")).not.toBeInTheDocument();
  });

  it("renders the import failure reason when the import failed", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(
      mockRecipe({
        importStatus: "Failed",
        importFailureReason: "The page contains no usable recipe metadata.",
      }),
    );

    render(<RecipeDetailPage />);

    expect(await screen.findByText("Import Failed")).toBeInTheDocument();
    expect(
      screen.getByText("The page contains no usable recipe metadata."),
    ).toBeInTheDocument();
  });

  it("reimports the recipe and shows the importing view when Reimport clicked", async () => {
    vi.mocked(hestiaApi.getRecipe)
      .mockResolvedValueOnce(mockRecipe())
      .mockResolvedValue(mockRecipe({ importStatus: "Importing" }));
    vi.mocked(hestiaApi.reimportRecipe).mockResolvedValueOnce({
      id: "test-recipe-1",
    });

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(screen.getByRole("button", { name: /reimport/i }));

    await waitFor(() => {
      expect(hestiaApi.reimportRecipe).toHaveBeenCalledWith("test-recipe-1");
    });

    expect(await screen.findByText("Importing recipe...")).toBeInTheDocument();
  });

  it("retries the import from the failed view", async () => {
    vi.mocked(hestiaApi.getRecipe)
      .mockResolvedValueOnce(
        mockRecipe({
          importStatus: "Failed",
          importFailureReason: "The page contains no usable recipe metadata.",
        }),
      )
      .mockResolvedValue(mockRecipe({ importStatus: "Importing" }));
    vi.mocked(hestiaApi.reimportRecipe).mockResolvedValueOnce({
      id: "test-recipe-1",
    });

    render(<RecipeDetailPage />);

    await screen.findByText("Import Failed");

    fireEvent.click(screen.getByRole("button", { name: /retry import/i }));

    await waitFor(() => {
      expect(hestiaApi.reimportRecipe).toHaveBeenCalledWith("test-recipe-1");
    });

    expect(await screen.findByText("Importing recipe...")).toBeInTheDocument();
  });

  it("renders an error banner when reimport fails", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    vi.mocked(hestiaApi.reimportRecipe).mockRejectedValueOnce(
      new ApiError(500, "Internal server error"),
    );

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(screen.getByRole("button", { name: /reimport/i }));

    await waitFor(() => {
      expect(screen.getByRole("alert")).toHaveTextContent(
        "Internal server error",
      );
    });
  });

  it("hides the Reimport button when the recipe has no source URL", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(
      mockRecipe({ sourceUrl: null }),
    );

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    expect(
      screen.queryByRole("button", { name: /reimport/i }),
    ).not.toBeInTheDocument();
  });

  it("shows the add-to-list button when the recipe is not in the shopping list", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    vi.mocked(hestiaApi.getShoppingList).mockResolvedValueOnce({
      recipeIds: [],
      recipes: [],
      consolidatedIngredients: [],
      manualItems: [],
      checkedItemIds: [],
    });

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    expect(
      screen.getByRole("button", { name: /add to shopping list/i }),
    ).toBeInTheDocument();
  });

  it("shows the in-list button when the recipe is already in the shopping list", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    vi.mocked(hestiaApi.getShoppingList).mockResolvedValueOnce({
      recipeIds: ["test-recipe-1"],
      recipes: [{ id: "test-recipe-1", title: "Chocolate Cake" }],
      consolidatedIngredients: [],
      manualItems: [],
      checkedItemIds: [],
    });

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    expect(
      screen.getByRole("button", { name: /in shopping list/i }),
    ).toBeInTheDocument();
  });

  it("toggles the recipe in the shopping list and refetches the list", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    vi.mocked(hestiaApi.toggleRecipeInShoppingList).mockResolvedValueOnce({
      recipeId: "test-recipe-1",
      isInList: true,
    });

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(
      screen.getByRole("button", { name: /add to shopping list/i }),
    );

    await waitFor(() => {
      expect(hestiaApi.toggleRecipeInShoppingList).toHaveBeenCalledTimes(1);
      expect(hestiaApi.toggleRecipeInShoppingList).toHaveBeenCalledWith(
        "test-recipe-1",
      );
      expect(hestiaApi.getShoppingList).toHaveBeenCalledTimes(2);
    });
  });

  it("renders an error banner when toggling the shopping list membership fails", async () => {
    vi.mocked(hestiaApi.getRecipe).mockResolvedValueOnce(mockRecipe());
    vi.mocked(hestiaApi.toggleRecipeInShoppingList).mockRejectedValueOnce(
      new ApiError(500, "Failed to update list"),
    );

    render(<RecipeDetailPage />);

    await screen.findByText("Chocolate Cake");

    fireEvent.click(
      screen.getByRole("button", { name: /add to shopping list/i }),
    );

    await waitFor(() => {
      expect(screen.getByRole("alert")).toHaveTextContent(
        "Failed to update list",
      );
    });
  });
});
