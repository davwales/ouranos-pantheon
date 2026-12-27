import { MarketRedirectView } from "@/app/(plutus)/_components/market-redirect-view";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const router = vi.hoisted(() => ({ replace: vi.fn() }));
const plutusApi = vi.hoisted(() => ({ getAllMarkets: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => router }));
vi.mock("@/app/(plutus)/_api/plutus", () => ({ plutusApi }));

describe("MarketRedirectView", () => {
  beforeEach(() => {
    vi.resetAllMocks();
    useCurrentMarketStore.setState({ marketId: null });
    plutusApi.getAllMarkets.mockResolvedValue([
      { id: "m1", name: "FFXIV" },
      { id: "m2", name: "OSRS" },
    ]);
  });

  it.each([
    { name: "NoneRemembered", remembered: null, expected: "/plutus/m1" },
    { name: "OneRemembered", remembered: "m2", expected: "/plutus/m2" },
    { name: "RememberedOneIsGone", remembered: "deleted", expected: "/plutus/m1" },
  ])("When$name_ShouldOpen_$expected", async ({ remembered, expected }) => {
    // Arrange
    useCurrentMarketStore.setState({ marketId: remembered });

    // Act
    render(<MarketRedirectView />);

    // Assert
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith(expected));
  });

  it.each([
    { view: "explorer", expected: "/plutus/m1/explorer" },
    { view: "unknown", expected: "/plutus/m1" },
  ])("WhenViewIs_$view_ShouldOpen_$expected", async ({ view, expected }) => {
    // Act
    render(<MarketRedirectView view={view} />);

    // Assert
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith(expected));
  });

  it("WhenNoMarketsExist_ShouldSaySo", async () => {
    // Arrange
    plutusApi.getAllMarkets.mockResolvedValue([]);

    // Act
    render(<MarketRedirectView />);

    // Assert
    expect(await screen.findByText("There are no markets yet.")).toBeInTheDocument();
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("WhenLoadingFails_ShouldOfferRetry", async () => {
    // Arrange
    plutusApi.getAllMarkets.mockRejectedValueOnce(new Error("Gateway down"));
    render(<MarketRedirectView />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Gateway down");

    // Act
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    // Assert
    await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/plutus/m1"));
  });
});
