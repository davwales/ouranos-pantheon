import { type PositionExit } from "@/app/(plutus)/_api/plutus";
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { PositionExitSummary } from "./position-exit-summary";

function positionExit(overrides: Partial<PositionExit>): PositionExit {
  return {
    positionId: "buy-1",
    symbolId: "symbol-1",
    symbolName: "Symbol",
    unitCost: 1000,
    quantity: 5,
    heldSince: "2026-01-01T00:00:00Z",
    action: "Sell",
    cutPrice: 900,
    breakEvenPrice: 1020,
    listedQuantity: 0,
    ...overrides,
  };
}

describe("PositionExitSummary", () => {
  it("WhenActionsDiffer_ShouldCountEachAndTotalTheProfit", () => {
    // Arrange
    const exits = [
      positionExit({ action: "Sell", unrealizedProfit: 500 }),
      positionExit({ action: "Cut", unrealizedProfit: -2500 }),
      positionExit({ action: "Cut", unrealizedProfit: -1000 }),
      positionExit({ action: "NoPrice", unrealizedProfit: null }),
    ];

    // Act
    render(<PositionExitSummary exits={exits} stopLoss={0.1} graceDays={7} />);

    // Assert
    expect(
      screen.getByText(
        "2 cut · 1 sell · 1 no price · -3.00K unrealized after tax · cut when the market is 10% below cost after 7 days",
      ),
    ).toBeInTheDocument();
  });
});
