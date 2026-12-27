import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { type BacktestConcentration } from "@/app/(plutus)/_api/plutus";
import { BacktestConcentrationCard } from "./backtest-concentration-card";

const concentrated: BacktestConcentration = {
  symbolsTraded: 21,
  topSymbolName: "Rare Robe",
  topSymbolProfitShare: 0.925,
  returnPercentExcludingTopSymbol: 0.0123,
  isConcentrated: true,
};

describe("BacktestConcentrationCard", () => {
  it("WhenConcentrated_ShouldFlagAndExplain", () => {
    // Arrange & Act
    render(<BacktestConcentrationCard concentration={concentrated} />);

    // Assert
    expect(screen.getByText("Concentrated")).toBeDefined();
    expect(
      screen.getByText(
        "93% of the profit came from Rare Robe. Without it the return is 1.23%.",
      ),
    ).toBeDefined();
    expect(screen.getByText("21")).toBeDefined();
    expect(screen.getByText("92.5%")).toBeDefined();
  });

  it("WhenNotConcentrated_ShouldShowFiguresWithoutFlag", () => {
    // Arrange & Act
    render(
      <BacktestConcentrationCard
        concentration={{
          ...concentrated,
          topSymbolProfitShare: 0.151,
          isConcentrated: false,
        }}
      />,
    );

    // Assert
    expect(screen.queryByText("Concentrated")).toBeNull();
    expect(screen.queryByText(/of the profit came from/)).toBeNull();
    expect(screen.getByText("15.1%")).toBeDefined();
  });

  it("WhenNoSymbolIsProfitable_ShouldShowPlaceholders", () => {
    // Arrange & Act
    render(
      <BacktestConcentrationCard
        concentration={{
          symbolsTraded: 2,
          topSymbolName: null,
          topSymbolProfitShare: null,
          returnPercentExcludingTopSymbol: -0.03,
          isConcentrated: false,
        }}
      />,
    );

    // Assert
    expect(screen.getAllByText("-")).toHaveLength(2);
    expect(screen.getByText("-3.00%")).toBeDefined();
  });
});
