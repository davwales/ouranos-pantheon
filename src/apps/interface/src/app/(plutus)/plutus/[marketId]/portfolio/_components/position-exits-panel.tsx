"use client";

import ResponsiveDataTable from "@/components/shared/responsive-data-table/responsive-data-table";
import { Typography } from "@/components/shared/typography";
import { Button } from "@/components/ui/button";
import { type ApiState, errorOf } from "@/hooks/use-api";
import {
  type GetPositionExitsResponse,
  type Position,
  type PositionExit,
  plutusApi,
} from "@/app/(plutus)/_api/plutus";
import { useMemo, useState } from "react";
import { makePositionExitColumns } from "./position-exit-columns";
import { PositionExitSummary } from "./position-exit-summary";

const COLLAPSED_ROWS = 10;

type PositionExitsPanelProps = {
  marketId: string;
  state: ApiState<GetPositionExitsResponse>;
  onRetry: () => void;
  onCreateSell: (exit: PositionExit) => void;
  /** Receives the pending sell with its price changed to the suggested one, not saved yet. */
  onReprice: (sell: Position) => void;
};

/** Bought positions that are not sold yet, with the price to sell or cut each one at. */
export function PositionExitsPanel({
  marketId,
  state,
  onRetry,
  onCreateSell,
  onReprice,
}: PositionExitsPanelProps) {
  const [expanded, setExpanded] = useState(false);
  const [repriceError, setRepriceError] = useState<string | null>(null);

  const columns = useMemo(() => {
    const reprice = async (exit: PositionExit) => {
      if (!exit.listedPositionId) return;

      setRepriceError(null);
      try {
        const sell = await plutusApi.getPosition(exit.listedPositionId);
        onReprice({ ...sell, cost: exit.sellPrice ?? sell.cost });
      } catch (err) {
        setRepriceError(
          err instanceof Error ? err.message : "Failed to load the sell",
        );
      }
    };

    return makePositionExitColumns(marketId, {
      onCreateSell,
      onReprice: reprice,
    });
  }, [marketId, onCreateSell, onReprice]);

  const exits = state.data?.exits ?? [];
  if (state.status === "success" && exits.length === 0) {
    return null;
  }

  return (
    <section className="mt-8 space-y-2">
      <Typography variant="h4">Held Positions</Typography>
      {state.data && exits.length > 0 && (
        <PositionExitSummary {...state.data} />
      )}
      {repriceError && (
        <p className="text-sm text-destructive">{repriceError}</p>
      )}
      <ResponsiveDataTable
        columns={columns}
        data={expanded ? exits : exits.slice(0, COLLAPSED_ROWS)}
        loading={state.status === "loading" && !state.data}
        error={errorOf(state)}
        onRetry={onRetry}
        disablePagination
        disableSorting
        disableFiltering
        className="overflow-hidden"
      />
      {exits.length > COLLAPSED_ROWS && (
        <Button
          variant="link"
          size="sm"
          onClick={() => setExpanded((current) => !current)}
        >
          {expanded ? "Show fewer" : `Show all ${exits.length}`}
        </Button>
      )}
    </section>
  );
}
