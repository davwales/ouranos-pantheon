import ClipboardCopy from "@/components/shared/clipboard-copy";
import { PrettyNumber } from "@/components/shared/pretty-number";
import { type ExtendedColumnDef } from "@/components/shared/responsive-data-table";
import { type GetMarketForecastRow } from "@/app/(plutus)/_api/plutus";
import { OriginLink } from "@/components/shared/breadcrumbs";
import {
  forecastAgeDays,
  formatForecastAge,
} from "@/app/(plutus)/_components/forecast-utils";
import { cn } from "@/lib/utils";

export function makeMarketForecastColumns(
  marketId: string,
): ExtendedColumnDef<GetMarketForecastRow>[] {
  return [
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
      filterConfig: {
        type: "string",
        operators: ["eq", "neq", "contains", "startsWith", "endsWith"],
        searchable: true,
      },
    },
    {
      id: "symbolSubcode",
      header: "Subcode",
      accessorFn: (x) => x.symbolSubcode,
      filterConfig: {
        type: "string",
        operators: ["eq", "neq", "contains", "startsWith", "endsWith"],
      },
    },
    {
      id: "generatedAt",
      header: "Generated",
      accessorFn: (x) => x.generatedAt,
      cell: ({ getValue }) => {
        const generatedAt = getValue<string>();
        return (
          <span
            title={new Date(generatedAt).toLocaleString()}
            className={cn(
              forecastAgeDays(generatedAt) > 0 &&
                "text-amber-600 dark:text-amber-400",
            )}
          >
            {formatForecastAge(generatedAt)}
          </span>
        );
      },
    },
    {
      id: "latest.averagePrice",
      header: "Baseline Price",
      accessorFn: (x) => x.latest.averagePrice,
      cell: ({ getValue }) => (
        <ClipboardCopy value={getValue<number>()}>
          <PrettyNumber number={getValue<number>()} />
        </ClipboardCopy>
      ),
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "dayOne.averagePrice",
      header: "Day 1 Price",
      accessorFn: (x) => x.dayOne.averagePrice,
      cell: ({ getValue }) => (
        <ClipboardCopy value={getValue<number>()}>
          <PrettyNumber number={getValue<number>()} />
        </ClipboardCopy>
      ),
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "daySeven.averagePrice",
      header: "Day 7 Price",
      accessorFn: (x) => x.daySeven.averagePrice,
      cell: ({ getValue }) => (
        <ClipboardCopy value={getValue<number>()}>
          <PrettyNumber number={getValue<number>()} />
        </ClipboardCopy>
      ),
    },
    {
      id: "pathMargin",
      header: "Day 1–7 Margin",
      accessorFn: (x) => x.pathMargin,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
    },
    {
      id: "pathReturn",
      header: "Day 1–7 Return",
      accessorFn: (x) => x.pathReturn,
      cell: ({ getValue }) => <>{(getValue<number>() * 100).toFixed(1)}%</>,
    },
    {
      id: "dayOne.margin",
      header: "Day 1 Margin",
      accessorFn: (x) => x.dayOne.margin,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "dayOne.gain",
      header: "Day 1 Gain",
      accessorFn: (x) => x.dayOne.gain,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "dayTwo.averagePrice",
      header: "Day 2 Price",
      accessorFn: (x) => x.dayTwo.averagePrice,
      cell: ({ getValue }) => (
        <ClipboardCopy value={getValue<number>()}>
          <PrettyNumber number={getValue<number>()} />
        </ClipboardCopy>
      ),
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "dayTwo.margin",
      header: "Day 2 Margin",
      accessorFn: (x) => x.dayTwo.margin,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "dayTwo.gain",
      header: "Day 2 Gain",
      accessorFn: (x) => x.dayTwo.gain,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
  ];
}
