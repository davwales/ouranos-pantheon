import { MarketCrumb } from "@/app/(plutus)/plutus/[marketId]/_components/market-crumb";
import { useBreadcrumbStore } from "@/stores/breadcrumb-store";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";
import { usePlutusStore } from "@/app/(plutus)/_stores/plutus-store";
import { render } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

function explorerSkip(): number | undefined {
  return usePlutusStore.getState().explorerTableState.pagination?.skip;
}

describe("MarketCrumb", () => {
  beforeEach(() => {
    useBreadcrumbStore.setState({ labels: {}, switchers: {} });
    usePlutusStore.setState({
      explorerTableState: { pagination: { pageSize: 10, skip: 20, take: 10 } },
    });
  });

  it("WhenAnotherMarketOpens_ShouldRememberItAndGoToTheFirstPage", () => {
    // Arrange
    useCurrentMarketStore.setState({ marketId: "m1" });

    // Act
    render(<MarketCrumb id="m2" name="OSRS" />);

    // Assert
    expect(useCurrentMarketStore.getState().marketId).toBe("m2");
    expect(explorerSkip()).toBe(0);
  });

  it("WhenTheSameMarketOpens_ShouldKeepThePage", () => {
    // Arrange
    useCurrentMarketStore.setState({ marketId: "m2" });

    // Act
    render(<MarketCrumb id="m2" name="OSRS" />);

    // Assert
    expect(explorerSkip()).toBe(20);
  });

  it("WhenUnmounted_ShouldKeepTheNameButRemoveTheSelect", () => {
    // Arrange
    const { unmount } = render(<MarketCrumb id="m2" name="OSRS" />);
    expect(useBreadcrumbStore.getState().switchers).toHaveProperty("m2");

    // Act
    unmount();

    // Assert
    expect(useBreadcrumbStore.getState().switchers).toEqual({});
    expect(useBreadcrumbStore.getState().labels).toEqual({ m2: "OSRS" });
  });
});
