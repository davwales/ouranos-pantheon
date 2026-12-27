import { describe, expect, it } from "vitest";
import {
  type ForecastPrediction,
  type GetMarketForecastRow,
} from "@/app/(plutus)/_api/plutus";
import {
  forecastAgeDays,
  formatForecastAge,
  predictionForToday,
} from "./forecast-utils";

const GENERATED_AT = "2026-12-01T00:00:13Z";

function prediction(averagePrice: number): ForecastPrediction {
  return {
    averagePrice,
    minPrice: 0,
    maxPrice: 0,
    volume: 0,
    margin: 0,
    gain: 0,
    averagePriceDelta: 0,
    minPriceDelta: 0,
    maxPriceDelta: 0,
    volumeDelta: 0,
    gainDelta: 0,
  };
}

const forecast: GetMarketForecastRow = {
  id: "f",
  marketId: "m",
  symbolId: "s",
  symbolName: "Gold",
  generatedAt: GENERATED_AT,
  latest: { averagePrice: 100, minPrice: 0, maxPrice: 0, volume: 0 },
  dayOne: prediction(1),
  dayTwo: prediction(2),
  dayThree: prediction(3),
  dayFour: prediction(4),
  dayFive: prediction(5),
  daySix: prediction(6),
  daySeven: prediction(7),
  pathMargin: 6,
  pathReturn: 0.06,
};

describe("forecastAgeDays", () => {
  it("counts UTC days, not elapsed 24-hour periods", () => {
    expect(
      forecastAgeDays(GENERATED_AT, new Date("2026-12-01T23:59:00Z")),
    ).toBe(0);
    expect(
      forecastAgeDays(GENERATED_AT, new Date("2026-12-02T00:00:01Z")),
    ).toBe(1);
  });
});

describe("formatForecastAge", () => {
  it.each([
    ["2026-12-01T12:00:00Z", "Today"],
    ["2026-12-02T12:00:00Z", "Yesterday"],
    ["2026-12-04T12:00:00Z", "3 days ago"],
  ])("at %s reads %s", (now, expected) => {
    expect(formatForecastAge(GENERATED_AT, new Date(now))).toBe(expected);
  });
});

describe("predictionForToday", () => {
  it("is day one on the day the forecast was generated", () => {
    expect(
      predictionForToday(forecast, new Date("2026-12-01T12:00:00Z")),
    ).toBe(forecast.dayOne);
  });

  it("moves to a later day as the forecast ages", () => {
    expect(
      predictionForToday(forecast, new Date("2026-12-04T12:00:00Z")),
    ).toBe(forecast.dayFour);
  });

  it("is undefined once every predicted day has passed", () => {
    expect(
      predictionForToday(forecast, new Date("2026-12-08T12:00:00Z")),
    ).toBeUndefined();
  });
});
