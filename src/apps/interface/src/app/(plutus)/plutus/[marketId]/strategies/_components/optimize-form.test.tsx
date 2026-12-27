import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { plutusApi } from "@/app/(plutus)/_api/plutus";
import { OptimizeForm } from "./optimize-form";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push }),
}));

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { optimizeStrategy: vi.fn() },
}));

describe("OptimizeForm", () => {
  it("WhenOptimizationStarted_ShouldNavigateToTheNewBacktest", async () => {
    // Arrange
    vi.mocked(plutusApi.optimizeStrategy).mockResolvedValue({
      backtestId: "backtest-1",
    });
    const onDone = vi.fn();
    render(
      <OptimizeForm
        strategyId="strategy-1"
        marketId="market-1"
        configuration={{ mode: "Swing", inputWeights: [] }}
        onDone={onDone}
      />,
    );

    // Act
    fireEvent.click(screen.getByRole("button", { name: "Start Optimization" }));

    // Assert
    await waitFor(() =>
      expect(push).toHaveBeenCalledWith(
        "/plutus/market-1/strategies/strategy-1/backtests/backtest-1",
      ),
    );
    expect(onDone).toHaveBeenCalledOnce();
    expect(
      vi.mocked(plutusApi.optimizeStrategy).mock.calls[0][1].randomSeed,
    ).toBeUndefined();
  });

  it("WhenRandomSeedEntered_ShouldSendIt", async () => {
    // Arrange
    vi.mocked(plutusApi.optimizeStrategy).mockClear();
    vi.mocked(plutusApi.optimizeStrategy).mockResolvedValue({
      backtestId: "backtest-2",
    });
    render(
      <OptimizeForm
        strategyId="strategy-1"
        marketId="market-1"
        configuration={{ mode: "Swing", inputWeights: [] }}
        onDone={vi.fn()}
      />,
    );

    // Act
    fireEvent.click(
      screen.getByRole("button", { name: "Show Advanced Options" }),
    );
    const seed = screen.getByPlaceholderText("Random");
    fireEvent.change(seed, { target: { value: "1234" } });
    fireEvent.blur(seed);
    fireEvent.click(screen.getByRole("button", { name: "Start Optimization" }));

    // Assert
    await waitFor(() =>
      expect(plutusApi.optimizeStrategy).toHaveBeenCalledWith(
        "strategy-1",
        expect.objectContaining({ randomSeed: 1234 }),
      ),
    );
  });
});
