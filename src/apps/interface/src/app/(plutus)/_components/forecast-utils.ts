import {
  type ForecastPrediction,
  type GetMarketForecastRow,
} from "@/app/(plutus)/_api/plutus";

const MS_PER_DAY = 86_400_000;

function utcDay(date: Date): number {
  return Math.floor(date.getTime() / MS_PER_DAY);
}

/** Whole UTC days since the forecast was generated: 0 on the day it was generated. */
export function forecastAgeDays(
  generatedAt: string,
  now: Date = new Date(),
): number {
  return utcDay(now) - utcDay(new Date(generatedAt));
}

/** "Today", "Yesterday" or "3 days ago", by UTC day like the forecast job. */
export function formatForecastAge(
  generatedAt: string,
  now: Date = new Date(),
): string {
  const age = forecastAgeDays(generatedAt, now);
  if (age <= 0) return "Today";
  return age === 1 ? "Yesterday" : `${age} days ago`;
}

/**
 * The prediction for the current UTC day. Day one is the day the forecast was generated, so an
 * older forecast answers with a later day; undefined once every predicted day has passed.
 */
export function predictionForToday(
  forecast: GetMarketForecastRow,
  now: Date = new Date(),
): ForecastPrediction | undefined {
  const days = [
    forecast.dayOne,
    forecast.dayTwo,
    forecast.dayThree,
    forecast.dayFour,
    forecast.dayFive,
    forecast.daySix,
    forecast.daySeven,
  ];

  return days[Math.max(0, forecastAgeDays(forecast.generatedAt, now))];
}
