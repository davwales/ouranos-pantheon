"use client";

import ClipboardCopy from "@/components/shared/clipboard-copy";
import { PrettyNumber } from "@/components/shared/pretty-number";
import { ExtendedColumnDef } from "@/components/shared/responsive-data-table";
import ResponsiveDataTable from "@/components/shared/responsive-data-table/responsive-data-table";
import { Typography } from "@/components/shared/typography";
import { PlutusState, usePlutusStore } from "@/app/(plutus)/_stores/plutus-store";
import { errorOf, useApi } from "@/hooks/use-api";
import useInterval from "@/hooks/use-interval";
import { Trade, plutusApi } from "@/app/(plutus)/_api/plutus";
import { formatDistance } from "date-fns";
import { OriginLink } from "@/components/shared/breadcrumbs";
import { useParams } from "next/navigation";
import { useMemo } from "react";
import { useShallow } from "zustand/react/shallow";

// Matches the output cache on /api/plutus/trades; polling faster only re-reads the cached page.
const POLL_INTERVAL_MS = 30_000;

export default function RecentMarketTrades() {
  const { marketId } = useParams<{ marketId: string }>();
  const [tableState, setTableState] = usePlutusStore(
    useShallow((state: PlutusState) => [
      state.recentTradesTableState,
      state.setRecentTradesTableState,
    ]),
  );

  const take =
    tableState.pagination?.take ?? tableState.pagination?.pageSize ?? 10;

  const [state, reexecute] = useApi(
    () =>
      plutusApi.getAllTrades(
        "OneYear",
        {
          filter: [`MarketId:eq:${marketId}`],
          sortField: "Timestamp",
          sortDirection: "desc",
          skip: 0,
          take,
        },
      ),
    [marketId, take],
  );

  useInterval(() => reexecute(), POLL_INTERVAL_MS);

  const columns: ExtendedColumnDef<Trade>[] = useMemo(
    () => [
      {
        id: "symbolName",
        header: "Name",
        accessorFn: (row) => row.symbolName,
        cell: ({ cell, row }) => (
          <OriginLink
            href={`/plutus/${marketId}/${row.original.symbolId}`}
            className="hover:underline"
          >
            {cell.getValue<string>()}
          </OriginLink>
        ),
      },
      {
        id: "symbolCode",
        header: "Code",
        accessorFn: (row) => row.symbolCode,
      },
      {
        id: "price",
        header: "Price",
        accessorFn: (row) => row.price,
        cell: ({ getValue }) => (
          <ClipboardCopy value={getValue<number>()}>
            <PrettyNumber number={getValue<number>()} />
          </ClipboardCopy>
        ),
      },
      {
        id: "volume",
        header: "Volume",
        accessorFn: (row) => row.volume,
        cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      },
      {
        id: "timestamp",
        header: "Timestamp",
        accessorFn: (row) => row.timestamp,
        cell: ({ getValue }) => (
          <>
            {formatDistance(new Date(getValue<string>()), new Date(), {
              addSuffix: true,
            })}
          </>
        ),
      },
    ],
    [marketId],
  );

  return (
    <div>
      <Typography variant="lead">Recent Trades</Typography>
      <ResponsiveDataTable
        columns={columns}
        data={state.data}
        loading={state.status === "loading" && !state.data}
        error={errorOf(state)}
        onRetry={reexecute}
        state={tableState}
        onStateChange={setTableState}
        disableFiltering
        disablePagination
        disableSorting
        className="my-2"
      />
    </div>
  );
}
