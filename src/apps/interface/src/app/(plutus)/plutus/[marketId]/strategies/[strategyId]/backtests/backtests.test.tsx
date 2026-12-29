import BacktestsPage from "@/app/(plutus)/plutus/[marketId]/strategies/[strategyId]/backtests/page";
import { type StrategyDetail, plutusApi } from "@/app/(plutus)/_api/plutus";
import { usePlutusStore } from "@/app/(plutus)/_stores/plutus-store";
import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const params = vi.hoisted(() => ({ marketId: "market-1", strategyId: "strategy-1" }));

vi.mock("next/navigation", () => ({
  useParams: () => params,
  usePathname: () => "/plutus/market-1/strategies/strategy-1/backtests",
  useRouter: () => ({ push: vi.fn() }),
}));

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getStrategy: vi.fn(), getAllBacktests: vi.fn() },
}));

function pageThrough(strategyId: string) {
  const { backtestsTableState, setBacktestsTableState } = usePlutusStore.getState();
  setBacktestsTableState(strategyId, {
    ...backtestsTableState,
    pagination: { pageSize: 10, skip: 10, take: 10 },
  });
}

describe("BacktestsPage", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    usePlutusStore.setState(usePlutusStore.getInitialState());
    vi.mocked(plutusApi.getStrategy).mockResolvedValue({ name: "Strategy" } as StrategyDetail);
    vi.mocked(plutusApi.getAllBacktests).mockResolvedValue({
      items: [],
      totalCount: 11,
      skip: 0,
      take: 10,
    });
  });

  it.each([
    { pagedStrategyId: "strategy-1", expectedSkip: 10 },
    { pagedStrategyId: "strategy-2", expectedSkip: 0 },
  ])(
    "WhenPagedThrough$pagedStrategyId_ShouldAskForSkip$expectedSkip",
    async ({ pagedStrategyId, expectedSkip }) => {
      // Arrange
      pageThrough(pagedStrategyId);

      // Act
      render(<BacktestsPage />);

      // Assert
      await waitFor(() =>
        expect(plutusApi.getAllBacktests).toHaveBeenCalledWith(
          "strategy-1",
          expect.objectContaining({ skip: expectedSkip }),
        ),
      );
    },
  );

  it("WhenOnlyThisPageIsEmpty_ShouldNotSayThereAreNoBacktests", async () => {
    // Act
    render(<BacktestsPage />);

    // Assert
    await waitFor(() => expect(screen.getByRole("button", { name: "Refresh" })).toBeEnabled());
    expect(screen.queryByText("No backtests yet")).not.toBeInTheDocument();
  });
});
