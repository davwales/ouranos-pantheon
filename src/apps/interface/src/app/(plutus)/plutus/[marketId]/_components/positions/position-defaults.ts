import {
  type Position,
  type PositionExit,
  type StrategyRecommendation,
} from "@/app/(plutus)/_api/plutus";

export type PositionDefaults = {
  cost?: number | null;
  quantity?: number | null;
  targetPrice?: number | null;
  strategyId?: string | null;
};

/** A sell about to be recorded for a buy. */
export type SellDraft = {
  buyPositionId: string;
  symbolId: string;
  symbolName: string;
  defaults: PositionDefaults;
};

export function defaultsFromRecommendation(
  recommendation: StrategyRecommendation,
  strategyId: string,
): PositionDefaults {
  return {
    cost: recommendation.buyPrice ?? recommendation.currentPrice,
    quantity: recommendation.suggestedVolume,
    targetPrice: recommendation.sellPrice ?? null,
    strategyId,
  };
}

export function defaultsForSellOf(buy: Position): PositionDefaults {
  return {
    cost: buy.targetPrice,
    quantity: buy.quantity,
    strategyId: buy.strategyId,
  };
}

export function sellDraftForBuy(buy: Position): SellDraft {
  return {
    buyPositionId: buy.id,
    symbolId: buy.symbolId,
    symbolName: buy.symbolName,
    defaults: defaultsForSellOf(buy),
  };
}

/** Covers only the units that no pending sell covers yet. */
export function sellDraftForExit(exit: PositionExit): SellDraft {
  return {
    buyPositionId: exit.positionId,
    symbolId: exit.symbolId,
    symbolName: exit.symbolName,
    defaults: {
      cost: exit.sellPrice,
      quantity: exit.quantity - exit.listedQuantity,
      strategyId: exit.strategyId,
    },
  };
}
