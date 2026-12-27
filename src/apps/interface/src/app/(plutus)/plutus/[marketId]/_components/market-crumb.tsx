"use client";

import { MarketSelect } from "@/app/(plutus)/plutus/[marketId]/_components/market-select";
import { useBreadcrumbLabel } from "@/components/shared/breadcrumbs";
import { type Market } from "@/app/(plutus)/_api/plutus";
import { useBreadcrumbStore } from "@/stores/breadcrumb-store";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";
import { usePlutusStore } from "@/app/(plutus)/_stores/plutus-store";
import { useLayoutEffect } from "react";

/** Puts the market select in the breadcrumb and makes this the market the Plutus menu links to. */
export function MarketCrumb({ id, name }: Pick<Market, "id" | "name">) {
  const setSwitcher = useBreadcrumbStore((state) => state.setSwitcher);
  const clearSwitcher = useBreadcrumbStore((state) => state.clearSwitcher);

  useBreadcrumbLabel(id, name);

  useLayoutEffect(() => {
    setSwitcher(id, <MarketSelect market={{ id, name }} />);
    return () => clearSwitcher(id);
  }, [id, name, setSwitcher, clearSwitcher]);

  useLayoutEffect(() => {
    const { marketId: previousId, setMarketId } = useCurrentMarketStore.getState();
    if (previousId === id) {
      return;
    }
    usePlutusStore.getState().resetPagination();
    setMarketId(id);
  }, [id]);

  return null;
}
