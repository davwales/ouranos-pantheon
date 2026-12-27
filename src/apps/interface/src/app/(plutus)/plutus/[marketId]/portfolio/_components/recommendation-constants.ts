import {
  type PositionLimit,
  type RecommendationGate,
} from "@/app/(plutus)/_api/plutus-types";

export const POSITION_LIMIT_LABELS: Record<PositionLimit, string> = {
  Budget: "Budget",
  Liquidity: "Liquidity",
  BuyLimit: "Buy limit",
};

/** Each label completes “<count> …”. */
export const RECOMMENDATION_GATE_LABELS: Record<RecommendationGate, string> = {
  NoQuote: "without a usable two-sided price",
  Illiquid: "too thinly traded",
  NoSignal: "without a signal score",
  BelowThreshold: "below the buy threshold",
  BelowMargin: "below the minimum margin",
  MaxPositions: "outranked once every position was filled",
  InsufficientBudget: "unaffordable with the budget left",
  OrderLimit: "held back by their order limit",
  AlreadyHeld: "already held",
};
