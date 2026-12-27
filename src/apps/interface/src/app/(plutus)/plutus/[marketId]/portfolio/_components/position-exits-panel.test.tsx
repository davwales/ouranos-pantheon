import { type ApiState } from "@/hooks/use-api";
import {
  type GetPositionExitsResponse,
  type Position,
  type PositionExit,
  plutusApi,
} from "@/app/(plutus)/_api/plutus";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { PositionExitsPanel } from "./position-exits-panel";

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getPosition: vi.fn() },
}));

vi.mock("@/components/shared/breadcrumbs", () => ({
  OriginLink: ({ children }: { children: React.ReactNode }) => (
    <span>{children}</span>
  ),
}));

vi.mock("@/components/shared/responsive-content", () => ({
  Content: ({
    type,
    children,
  }: {
    type: string;
    children: React.ReactNode;
  }) => (type === "desktop" ? <>{children}</> : null),
  ResponsiveContent: ({ children }: { children: React.ReactNode }) => (
    <>{children}</>
  ),
}));

function positionExit(overrides: Partial<PositionExit>): PositionExit {
  return {
    positionId: "buy-1",
    symbolId: "symbol-1",
    symbolName: "Symbol",
    unitCost: 1000,
    quantity: 5,
    heldSince: "2026-01-01T00:00:00Z",
    action: "Sell",
    sellPrice: 1100,
    cutPrice: 900,
    breakEvenPrice: 1020,
    marketPrice: 1050,
    unrealizedProfit: 145,
    unrealizedReturn: 0.029,
    listedQuantity: 0,
    ...overrides,
  };
}

function success(exits: PositionExit[]): ApiState<GetPositionExitsResponse> {
  return { status: "success", data: { exits, stopLoss: 0.1, graceDays: 7 } };
}

function renderPanel(state: ApiState<GetPositionExitsResponse>) {
  const onCreateSell = vi.fn();
  const onReprice = vi.fn();
  const view = render(
    <PositionExitsPanel
      marketId="market-1"
      state={state}
      onRetry={vi.fn()}
      onCreateSell={onCreateSell}
      onReprice={onReprice}
    />,
  );
  return { ...view, onCreateSell, onReprice };
}

describe("PositionExitsPanel", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("WhenNothingIsHeld_ShouldRenderNothing", () => {
    // Act
    const { container } = renderPanel(success([]));

    // Assert
    expect(container).toBeEmptyDOMElement();
  });

  it("WhenSymbolHasNoPrice_ShouldShowDashesInsteadOfNumbers", () => {
    // Arrange
    const exit = positionExit({
      action: "NoPrice",
      sellPrice: null,
      marketPrice: null,
      unrealizedProfit: null,
      unrealizedReturn: null,
    });

    // Act
    renderPanel(success([exit]));

    // Assert
    expect(screen.getByText("No price")).toBeInTheDocument();
    expect(screen.getAllByText("—")).toHaveLength(3);
  });

  it("WhenMoreThanTenAreHeld_ShouldShowTheRestOnRequest", () => {
    // Arrange
    const exits = Array.from({ length: 12 }, (_, i) =>
      positionExit({ positionId: `buy-${i}`, symbolName: `Symbol ${i}` }),
    );
    renderPanel(success(exits));
    expect(screen.queryByText("Symbol 11")).not.toBeInTheDocument();

    // Act
    fireEvent.click(screen.getByText("Show all 12"));

    // Assert
    expect(screen.getByText("Symbol 11")).toBeInTheDocument();
  });

  it("WhenNotFullyListed_ShouldCreateASell", () => {
    // Arrange
    const exit = positionExit({
      listedPositionId: "sell-1",
      listedPrice: 1300,
      listedQuantity: 2,
    });
    const { onCreateSell } = renderPanel(success([exit]));

    // Act
    fireEvent.click(screen.getByLabelText("Create sell for Symbol"));

    // Assert
    expect(onCreateSell).toHaveBeenCalledWith(exit);
    expect(plutusApi.getPosition).not.toHaveBeenCalled();
  });

  it("WhenFullyListed_ShouldRepriceThePendingSell", async () => {
    // Arrange
    const sell = { id: "sell-1", cost: 1300, notes: "keep" } as Position;
    vi.mocked(plutusApi.getPosition).mockResolvedValue(sell);
    const { onReprice } = renderPanel(
      success([
        positionExit({
          listedPositionId: "sell-1",
          listedPrice: 1300,
          listedQuantity: 5,
        }),
      ]),
    );

    // Act
    fireEvent.click(screen.getByLabelText("Reprice sell for Symbol"));

    // Assert
    await waitFor(() =>
      expect(onReprice).toHaveBeenCalledWith({ ...sell, cost: 1100 }),
    );
  });

  it("WhenThePendingSellCannotBeLoaded_ShouldSayWhy", async () => {
    // Arrange
    vi.mocked(plutusApi.getPosition).mockRejectedValue(new Error("Gone"));
    const { onReprice } = renderPanel(
      success([
        positionExit({ listedPositionId: "sell-1", listedQuantity: 5 }),
      ]),
    );

    // Act
    fireEvent.click(screen.getByLabelText("Reprice sell for Symbol"));

    // Assert
    expect(await screen.findByText("Gone")).toBeInTheDocument();
    expect(onReprice).not.toHaveBeenCalled();
  });
});
