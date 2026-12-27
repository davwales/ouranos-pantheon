import { render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { plutusApi } from "@/app/(plutus)/_api/plutus";
import { type GetMarketForecastRow } from "@/app/(plutus)/_api/plutus-types";
import MarketForecasts from "./page";

vi.mock("next/navigation", () => ({
  useParams: () => ({ marketId: "market-1" }),
}));

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getMarketForecasts: vi.fn() },
}));

vi.mock(
  "@/components/shared/responsive-data-table/responsive-data-table",
  () => ({ default: () => null }),
);

const NO_CURRENT_FORECASTS = /No current forecasts/;

function mockForecasts(items: GetMarketForecastRow[]) {
  vi.mocked(plutusApi.getMarketForecasts).mockResolvedValue({
    items,
    totalCount: items.length,
    skip: 0,
    take: 10,
  });
}

describe("MarketForecasts", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("WhenNoForecastIsCurrent_ShouldExplainWhyTheListIsEmpty", async () => {
    // Arrange
    mockForecasts([]);

    // Act
    render(<MarketForecasts />);

    // Assert
    expect(await screen.findByText(NO_CURRENT_FORECASTS)).toBeInTheDocument();
  });

  it("WhenLoaded_ShouldRankMovingForecastsByPathReturn", async () => {
    // Arrange
    mockForecasts([]);

    // Act
    render(<MarketForecasts />);

    // Assert
    await waitFor(() =>
      expect(plutusApi.getMarketForecasts).toHaveBeenCalledWith(
        "market-1",
        expect.objectContaining({
          sortField: "pathReturn",
          sortDirection: "desc",
          movingOnly: true,
        }),
      ),
    );
  });

  it("WhenForecastsAreCurrent_ShouldNotShowTheEmptyExplanation", async () => {
    // Arrange
    mockForecasts([{ id: "forecast-1" } as GetMarketForecastRow]);

    // Act
    render(<MarketForecasts />);

    // Assert
    await waitFor(() =>
      expect(plutusApi.getMarketForecasts).toHaveBeenCalled(),
    );
    expect(screen.queryByText(NO_CURRENT_FORECASTS)).toBeNull();
  });
});
