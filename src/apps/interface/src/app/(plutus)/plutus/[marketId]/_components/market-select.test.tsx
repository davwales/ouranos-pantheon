import { MarketSelect } from "@/app/(plutus)/plutus/[marketId]/_components/market-select";
import { useBreadcrumbStore } from "@/stores/breadcrumb-store";
import { fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const router = vi.hoisted(() => ({ push: vi.fn() }));
const plutusApi = vi.hoisted(() => ({ getAllMarkets: vi.fn() }));
const confirmLeave = vi.hoisted(() => vi.fn());

vi.mock("next/navigation", () => ({
  useRouter: () => router,
  usePathname: () => "/plutus/m1/explorer",
}));
vi.mock("@/app/(plutus)/_api/plutus", () => ({ plutusApi }));
vi.mock("@/hooks/use-unsaved-changes-guard", () => ({ confirmLeave }));

function openSelect() {
  fireEvent.keyDown(screen.getByRole("combobox", { name: "Market" }), { key: "ArrowDown" });
}

describe("MarketSelect", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    confirmLeave.mockReturnValue(true);
    useBreadcrumbStore.setState({ labels: {}, switchers: {} });
    plutusApi.getAllMarkets.mockResolvedValue([
      { id: "m1", name: "OSRS" },
      { id: "m2", name: "FFXIV" },
    ]);
  });

  it("WhenClosed_ShouldNameTheMarketWithoutLoadingTheOthers", () => {
    // Act
    render(<MarketSelect market={{ id: "m1", name: "OSRS" }} />);

    // Assert
    expect(screen.getByRole("combobox", { name: "Market" })).toHaveTextContent("OSRS");
    expect(plutusApi.getAllMarkets).not.toHaveBeenCalled();
  });

  it("WhenAnotherMarketIsChosen_ShouldOpenTheSameViewThere", async () => {
    // Arrange
    render(<MarketSelect market={{ id: "m1", name: "OSRS" }} />);
    openSelect();

    // Act
    fireEvent.click(await screen.findByRole("option", { name: "FFXIV" }));

    // Assert
    expect(router.push).toHaveBeenCalledWith("/plutus/m2/explorer");
    expect(useBreadcrumbStore.getState().labels).toEqual({ m2: "FFXIV" });
  });

  it("WhenLeavingIsDeclined_ShouldStay", async () => {
    // Arrange
    confirmLeave.mockReturnValue(false);
    render(<MarketSelect market={{ id: "m1", name: "OSRS" }} />);
    openSelect();

    // Act
    fireEvent.click(await screen.findByRole("option", { name: "FFXIV" }));

    // Assert
    expect(router.push).not.toHaveBeenCalled();
  });

  it("WhenLoadingFails_ShouldSaySoAndRetryOnReopen", async () => {
    // Arrange
    plutusApi.getAllMarkets.mockRejectedValueOnce(new Error("Gateway down"));
    render(<MarketSelect market={{ id: "m1", name: "OSRS" }} />);
    openSelect();
    expect(await screen.findByText("Couldn’t load the markets")).toBeInTheDocument();
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });

    // Act
    openSelect();

    // Assert
    expect(await screen.findByRole("option", { name: "FFXIV" })).toBeInTheDocument();
  });
});
