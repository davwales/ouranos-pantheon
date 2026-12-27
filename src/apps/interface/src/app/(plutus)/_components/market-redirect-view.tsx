"use client";

import { findMarketFeature, marketHref } from "@/app/(plutus)/navigation";
import { MarketOverviewSkeleton } from "@/app/(plutus)/_components/market-overview-skeleton";
import { Typography } from "@/components/shared/typography";
import { Button } from "@/components/ui/button";
import { useApi } from "@/hooks/use-api";
import { plutusApi } from "@/app/(plutus)/_api/plutus";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";
import { useRouter } from "next/navigation";
import { useEffect } from "react";

/** Opens `view`, or the Overview, in the last used market, or in the first one if that is gone. */
export function MarketRedirectView({ view }: { view?: string | string[] }) {
  const router = useRouter();
  const [state, retry] = useApi(() => plutusApi.getAllMarkets());
  const markets = state.data;

  useEffect(() => {
    if (!markets) {
      return;
    }
    const lastMarketId = useCurrentMarketStore.getState().marketId;
    const market = markets.find(({ id }) => id === lastMarketId) ?? markets[0];
    if (market) {
      router.replace(marketHref(market.id, findMarketFeature(view)?.segment));
    }
  }, [markets, view, router]);

  if (state.status === "error") {
    return (
      <div role="alert" className="flex flex-col items-center gap-2">
        <Typography variant="muted" className="text-destructive">
          Couldn’t load the markets: {state.error.message}
        </Typography>
        <Button variant="outline" size="sm" onClick={retry}>
          Retry
        </Button>
      </div>
    );
  }

  if (markets?.length === 0) {
    return <Typography variant="muted">There are no markets yet.</Typography>;
  }

  return <MarketOverviewSkeleton />;
}
