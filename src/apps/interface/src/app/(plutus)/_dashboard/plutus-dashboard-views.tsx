"use client";

import { plutusApi } from "@/app/(plutus)/_api/plutus";
import { CardSkeleton } from "@/components/shared/skeletons";
import { useApi } from "@/hooks/use-api";
import { ActiveBacktestsView } from "./active-backtests-view";
import { MarketMoversView } from "./market-movers-view";
import { OpenPositionsView } from "./open-positions-view";

/** The Plutus cards of the home page. They share one market list, so it is loaded here. */
export function PlutusDashboardViews() {
  const [marketsState] = useApi(() => plutusApi.getAllMarkets(), []);
  const markets = marketsState.data;

  if (!markets) {
    return (
      <>
        <CardSkeleton />
        <CardSkeleton />
        <CardSkeleton />
      </>
    );
  }

  return (
    <>
      <MarketMoversView markets={markets} />
      <OpenPositionsView markets={markets} />
      <ActiveBacktestsView markets={markets} />
    </>
  );
}
