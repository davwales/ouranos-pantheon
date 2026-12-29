import {
  act,
  fireEvent,
  render,
  renderHook,
  screen,
  waitFor,
} from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useUnsavedChangesGuard } from "@/hooks/use-unsaved-changes-guard";
import { CommandPalette } from "./command-palette";

const push = vi.hoisted(() => vi.fn());
const setTheme = vi.hoisted(() => vi.fn());
const plutusApi = vi.hoisted(() => ({
  getAllMarkets: vi.fn(),
  getAllSymbols: vi.fn(),
  getAllSymbolGroups: vi.fn(),
  getAllStrategies: vi.fn(),
  getAllRecipes: vi.fn(),
}));
const hestiaApi = vi.hoisted(() => ({ getAllRecipes: vi.fn() }));
const hermesApi = vi.hoisted(() => ({ getAllConversations: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push }) }));
vi.mock("next-themes", () => ({ useTheme: () => ({ setTheme }) }));
vi.mock("@/app/(plutus)/_api/plutus", () => ({ plutusApi }));
vi.mock("@/app/(hestia)/_api/hestia", () => ({ hestiaApi }));
vi.mock("@/app/(hermes)/_api/hermes", () => ({ hermesApi }));

const emptyPage = { items: [], totalCount: 0, skip: 0, take: 5 };

function pressShortcut() {
  act(() => {
    window.dispatchEvent(
      new KeyboardEvent("keydown", { key: "k", ctrlKey: true }),
    );
  });
}

describe("CommandPalette", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    plutusApi.getAllMarkets.mockResolvedValue([{ id: "m1", name: "OSRS" }]);
    plutusApi.getAllSymbols.mockResolvedValue({
      ...emptyPage,
      items: [{ id: "s1", marketId: "m1", name: "Dragon bolts" }],
    });
    plutusApi.getAllSymbolGroups.mockResolvedValue(emptyPage);
    plutusApi.getAllStrategies.mockResolvedValue(emptyPage);
    plutusApi.getAllRecipes.mockResolvedValue(emptyPage);
    hestiaApi.getAllRecipes.mockResolvedValue(emptyPage);
    hermesApi.getAllConversations.mockResolvedValue([]);
  });

  it("does not load data until it is opened", () => {
    render(<CommandPalette />);

    expect(plutusApi.getAllMarkets).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  });

  it("opens from the keyboard shortcut", async () => {
    render(<CommandPalette />);

    pressShortcut();

    expect(await screen.findByRole("dialog")).toBeInTheDocument();
    expect(await screen.findByText("New strategy")).toBeInTheDocument();
  });

  it("navigates to the selected page and closes", async () => {
    render(<CommandPalette />);
    fireEvent.click(
      screen.getByRole("button", { name: /open command palette/i }),
    );

    fireEvent.click(await screen.findByText("Shopping List"));

    expect(push).toHaveBeenCalledWith("/hestia/shopping-list");
    await waitFor(() =>
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument(),
    );
  });

  it("stays on the page when leaving unsaved changes is declined", async () => {
    vi.spyOn(window, "confirm").mockReturnValueOnce(false);
    renderHook(() => useUnsavedChangesGuard(true));
    render(<CommandPalette />);
    fireEvent.click(
      screen.getByRole("button", { name: /open command palette/i }),
    );

    fireEvent.click(await screen.findByText("Shopping List"));

    expect(push).not.toHaveBeenCalled();
  });

  it("switches the theme from an action", async () => {
    render(<CommandPalette />);
    pressShortcut();

    fireEvent.click(await screen.findByText("Use dark theme"));

    expect(setTheme).toHaveBeenCalledWith("dark");
    expect(push).not.toHaveBeenCalled();
  });

  it("searches entities once the query is long enough", async () => {
    render(<CommandPalette />);
    pressShortcut();
    await screen.findByText("New strategy");

    fireEvent.change(screen.getByRole("combobox"), {
      target: { value: "drag" },
    });

    fireEvent.click(await screen.findByText("Dragon bolts"));
    expect(plutusApi.getAllSymbols).toHaveBeenCalledWith({
      filter: ["name:like:drag"],
      take: 5,
    });
    expect(push).toHaveBeenCalledWith("/plutus/m1/s1");
  });

  describe("on a phone", () => {
    const desktopWidth = window.innerWidth;

    beforeEach(() => {
      window.innerWidth = 390;
    });

    afterEach(() => {
      window.innerWidth = desktopWidth;
    });

    it("pins the palette to the top and closes from its close button", async () => {
      render(<CommandPalette />);
      pressShortcut();

      const dialog = await screen.findByRole("dialog");
      expect(dialog).toHaveClass("top-2", "translate-y-0");
      expect(dialog.style.maxHeight).toBe("calc(100dvh - 1rem)");

      fireEvent.click(screen.getByRole("button", { name: "Close" }));

      await waitFor(() =>
        expect(screen.queryByRole("dialog")).not.toBeInTheDocument(),
      );
    });
  });

  it("stays centred without a close button on a wide screen", async () => {
    render(<CommandPalette />);
    pressShortcut();

    const dialog = await screen.findByRole("dialog");
    expect(dialog).not.toHaveClass("top-2");
    expect(
      screen.queryByRole("button", { name: "Close" }),
    ).not.toBeInTheDocument();
  });
});
