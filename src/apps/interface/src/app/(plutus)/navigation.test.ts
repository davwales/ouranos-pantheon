import { switchMarketHref, usePlutusNavigation } from "@/app/(plutus)/navigation";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";
import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

describe("switchMarketHref", () => {
  it.each([
    ["the Overview", "/plutus/m1", "/plutus/m2"],
    ["a view", "/plutus/m1/explorer", "/plutus/m2/explorer"],
    ["a create page", "/plutus/m1/groups/create", "/plutus/m2/groups"],
    ["a strategy", "/plutus/m1/strategies/s1", "/plutus/m2/strategies"],
    ["a backtest", "/plutus/m1/strategies/s1/backtests/b1", "/plutus/m2/strategies"],
    ["a symbol", "/plutus/m1/s1", "/plutus/m2"],
  ])("WhenOn_%s_ShouldOpenTheClosestPageOfTheOtherMarket", (_page, pathname, expected) => {
    expect(switchMarketHref(pathname, "m2")).toBe(expected);
  });
});

describe("usePlutusNavigation", () => {
  beforeEach(() => {
    useCurrentMarketStore.setState({ marketId: null });
  });

  function hrefs(): Record<string, string> {
    const { result } = renderHook(() => usePlutusNavigation());
    return Object.fromEntries(result.current.options.map(({ label, href }) => [label, href]));
  }

  it("WhenMarketKnown_ShouldLinkToItsViews", () => {
    // Arrange
    useCurrentMarketStore.setState({ marketId: "m1" });

    // Act & Assert
    expect(hrefs()).toMatchObject({
      Overview: "/plutus/m1",
      Explorer: "/plutus/m1/explorer",
      Portfolio: "/plutus/m1/portfolio",
    });
  });

  it("WhenNoMarketKnown_ShouldLetPlutusPickOneAndKeepTheView", () => {
    expect(hrefs()).toMatchObject({
      Overview: "/plutus",
      Explorer: "/plutus?view=explorer",
    });
  });
});
