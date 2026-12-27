"use client";

import { switchMarketHref } from "@/app/(plutus)/navigation";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { useApi } from "@/hooks/use-api";
import { confirmLeave } from "@/hooks/use-unsaved-changes-guard";
import { type Market, plutusApi } from "@/app/(plutus)/_api/plutus";
import { useBreadcrumbStore } from "@/stores/breadcrumb-store";
import { usePathname, useRouter } from "next/navigation";
import { useState } from "react";

/** Names the open market and switches to another one, staying on the same view. */
export function MarketSelect({ market }: { market: Pick<Market, "id" | "name"> }) {
  const router = useRouter();
  const pathname = usePathname();
  const setLabel = useBreadcrumbStore((state) => state.setLabel);
  const [isActivated, setIsActivated] = useState(false);
  const [state, retry] = useApi(
    async () => (isActivated ? plutusApi.getAllMarkets() : undefined),
    [isActivated],
  );
  const markets = state.data;

  const handleOpenChange = (open: boolean) => {
    if (!open) {
      return;
    }
    setIsActivated(true);
    if (state.status === "error") {
      retry();
    }
  };

  const handleChange = (marketId: string) => {
    const next = markets?.find(({ id }) => id === marketId);
    if (!next || !confirmLeave()) {
      return;
    }
    // Names the new market's breadcrumb while its page loads.
    setLabel(next.id, next.name);
    router.push(switchMarketHref(pathname, next.id));
  };

  return (
    <Select value={market.id} onValueChange={handleChange} onOpenChange={handleOpenChange}>
      <SelectTrigger
        size="sm"
        aria-label="Market"
        className="-mx-1.5 min-w-0 gap-1 border-0 bg-transparent px-1.5 py-0 font-medium shadow-none hover:bg-accent md:data-[size=sm]:h-5 dark:bg-transparent dark:hover:bg-accent"
      >
        <SelectValue>{market.name}</SelectValue>
      </SelectTrigger>
      <SelectContent position="popper" align="start">
        {(markets ?? [market]).map(({ id, name }) => (
          <SelectItem key={id} value={id}>
            {name}
          </SelectItem>
        ))}
        {!markets && (
          <p role="status" className="px-2 py-1.5 text-xs text-muted-foreground">
            {state.status === "error" ? "Couldn’t load the markets" : "Loading markets…"}
          </p>
        )}
      </SelectContent>
    </Select>
  );
}
