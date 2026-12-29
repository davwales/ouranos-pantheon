import ClipboardCopy from "@/components/shared/clipboard-copy";
import { PrettyNumber } from "@/components/shared/pretty-number";
import { type ExtendedColumnDef } from "@/components/shared/responsive-data-table";
import { type GetMarketTradesRow } from "@/app/(plutus)/_api/plutus";
import { OriginLink } from "@/components/shared/breadcrumbs";

export function explorerColumns(
  marketId: string,
): ExtendedColumnDef<GetMarketTradesRow>[] {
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
      accessorFn: (row) => row.symbolSubcode,
      filterConfig: {
        type: "string",
        operators: ["eq", "neq", "contains", "startsWith", "endsWith"],
      },
    },
    {
      id: "lowPrice",
      header: "Low Price",
      accessorFn: (row) => row.lowPrice,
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
      id: "highPrice",
      header: "High Price",
      accessorFn: (row) => row.highPrice,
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
      id: "averagePrice",
      header: "Average Price",
      accessorFn: (row) => row.averagePrice,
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
      id: "totalVolume",
      header: "Volume",
      accessorFn: (row) => row.totalVolume,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "limit",
      header: "Limit",
      accessorFn: (row) => row.limit,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "margin",
      header: "Margin",
      accessorFn: (row) => row.margin,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "totalGain",
      header: "Gain",
      accessorFn: (row) => row.totalGain,
      cell: ({ getValue }) => <PrettyNumber number={getValue<number>()} />,
      filterConfig: {
        type: "number",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
    {
      id: "roi",
      header: "ROI",
      accessorFn: (row) => row.roi,
      cell: ({ getValue }) => <>{(getValue<number>() * 100).toFixed(2)}%</>,
      filterConfig: {
        type: "percent",
        operators: ["eq", "neq", "gt", "gte", "lt", "lte"],
      },
    },
  ];
}
