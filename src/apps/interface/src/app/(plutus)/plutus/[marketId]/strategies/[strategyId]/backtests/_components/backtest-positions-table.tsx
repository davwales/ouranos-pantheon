"use client";

import { abbreviateNumber } from "@/components/shared/pretty-number";
import { PrettyNumber } from "@/components/shared/pretty-number/pretty-number";
import { type ExtendedColumnDef } from "@/components/shared/responsive-data-table";
import ResponsiveDataTable from "@/components/shared/responsive-data-table/responsive-data-table";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { BacktestPosition } from "@/app/(plutus)/_api/plutus";
import { useMemo } from "react";

export function BacktestPositionsTable({
  positions,
}: {
  positions: BacktestPosition[];
}) {
  const columns = useMemo<ExtendedColumnDef<BacktestPosition>[]>(
    () => [
      {
        id: "symbolName",
        header: "Symbol",
        accessorFn: (row) => row.symbolName,
      },
      {
        id: "entryPrice",
        header: "Entry Price",
        accessorFn: (row) => row.entryPrice,
        cell: ({ getValue }) => <PrettyNumber number={getValue() as number} />,
      },
      {
        id: "exitPrice",
        header: "Exit Price",
        accessorFn: (row) => row.exitPrice,
        cell: ({ getValue }) => <PrettyNumber number={getValue() as number} />,
      },
      {
        id: "volume",
        header: "Volume",
        accessorFn: (row) => row.volume,
        cell: ({ getValue }) => <PrettyNumber number={getValue() as number} />,
      },
      {
        id: "profitLoss",
        header: "P&L",
        accessorFn: (row) => row.profitLoss,
        cell: ({ getValue }) => {
          const val = getValue() as number;
          const color =
            val >= 0
              ? "text-green-600 dark:text-green-400"
              : "text-red-600 dark:text-red-400";
          return <span className={color}>{abbreviateNumber(val)}</span>;
        },
      },
      {
        id: "returnPercent",
        header: "Return %",
        accessorFn: (row) => row.returnPercent,
        cell: ({ getValue }) => {
          const val = getValue() as number;
          const color =
            val >= 0
              ? "text-green-600 dark:text-green-400"
              : "text-red-600 dark:text-red-400";
          return <span className={color}>{(val * 100).toFixed(2)}%</span>;
        },
      },
      {
        id: "entryTime",
        header: "Entry Time",
        accessorFn: (row) => row.entryTime,
        cell: ({ getValue }) => new Date(getValue() as string).toLocaleString(),
      },
      {
        id: "exitTime",
        header: "Exit Time",
        accessorFn: (row) => row.exitTime,
        cell: ({ getValue }) => new Date(getValue() as string).toLocaleString(),
      },
    ],
    [],
  );

  return (
    <Card>
      <CardHeader>
        <CardTitle>Positions ({positions.length})</CardTitle>
      </CardHeader>
      <CardContent>
        <ResponsiveDataTable
          columns={columns}
          data={positions}
          disablePagination
          disableSorting
          disableFiltering
        />
      </CardContent>
    </Card>
  );
}
