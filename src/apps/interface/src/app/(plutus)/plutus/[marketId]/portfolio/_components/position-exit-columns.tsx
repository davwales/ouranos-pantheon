import { OriginLink } from "@/components/shared/breadcrumbs";
import { abbreviateNumber } from "@/components/shared/pretty-number/abbreviate-number";
import { type ExtendedColumnDef } from "@/components/shared/responsive-data-table";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { type PositionExit } from "@/app/(plutus)/_api/plutus";
import { cn } from "@/lib/utils";
import { Pencil, Plus } from "lucide-react";
import { EXIT_ACTIONS } from "./position-exit-constants";

type Column = ExtendedColumnDef<PositionExit>;

type PositionExitActions = {
  onCreateSell: (exit: PositionExit) => void;
  onReprice: (exit: PositionExit) => void;
};

function UnrealizedProfit({ exit }: { exit: PositionExit }) {
  if (exit.unrealizedProfit == null || exit.unrealizedReturn == null) {
    return <span className="text-muted-foreground">—</span>;
  }

  return (
    <span
      className={cn(
        "tabular-nums",
        exit.unrealizedProfit < 0 ? "text-red-500" : "text-green-600",
      )}
    >
      {abbreviateNumber(exit.unrealizedProfit)} (
      {(exit.unrealizedReturn * 100).toFixed(1)}%)
    </span>
  );
}

function SellPrice({ exit }: { exit: PositionExit }) {
  return (
    <div className="tabular-nums text-right md:text-left">
      <span className="font-medium">
        {exit.sellPrice == null ? "—" : abbreviateNumber(exit.sellPrice)}
      </span>
      {exit.listedPrice != null && (
        <span className="block text-xs text-muted-foreground">
          listed at {abbreviateNumber(exit.listedPrice)}
        </span>
      )}
    </div>
  );
}

/** Units without a pending sell get a new one; otherwise the pending sell is repriced. */
function ExitButton({
  exit,
  onCreateSell,
  onReprice,
}: { exit: PositionExit } & PositionExitActions) {
  const isListed = exit.listedQuantity >= exit.quantity;

  return (
    <Button
      variant="ghost"
      size="icon"
      className="h-7 w-7"
      aria-label={`${isListed ? "Reprice" : "Create"} sell for ${exit.symbolName}`}
      onClick={() => (isListed ? onReprice(exit) : onCreateSell(exit))}
    >
      {isListed ? <Pencil className="w-4 h-4" /> : <Plus className="w-4 h-4" />}
    </Button>
  );
}

export function makePositionExitColumns(
  marketId: string,
  actions: PositionExitActions,
): Column[] {
  return [
    {
      id: "symbol",
      header: "Symbol",
      accessorFn: (row) => row.symbolName,
      cell: ({ row }) => (
        <OriginLink
          href={`/plutus/${marketId}/${row.original.symbolId}`}
          className="font-medium hover:underline truncate"
        >
          {row.original.symbolName}
          {row.original.symbolSubcode ? ` (${row.original.symbolSubcode})` : ""}
        </OriginLink>
      ),
    },
    {
      id: "action",
      header: "Action",
      accessorFn: (row) => row.action,
      cell: ({ row }) => {
        const action = EXIT_ACTIONS[row.original.action];
        return (
          <Badge className={action.className} title={action.hint}>
            {action.label}
          </Badge>
        );
      },
    },
    {
      id: "sellPrice",
      header: "Sell At",
      accessorFn: (row) => row.sellPrice,
      cell: ({ row }) => <SellPrice exit={row.original} />,
    },
    {
      id: "held",
      header: "Held",
      accessorFn: (row) => row.quantity,
      cell: ({ row }) => (
        <span className="tabular-nums">
          {row.original.quantity.toLocaleString("en-US")} @{" "}
          {abbreviateNumber(row.original.unitCost)}
        </span>
      ),
    },
    {
      id: "marketPrice",
      header: "Market",
      accessorFn: (row) => row.marketPrice,
      cell: ({ row }) => (
        <span className="tabular-nums">
          {row.original.marketPrice == null
            ? "—"
            : abbreviateNumber(row.original.marketPrice)}
        </span>
      ),
    },
    {
      id: "unrealizedProfit",
      header: "Profit",
      accessorFn: (row) => row.unrealizedProfit,
      cell: ({ row }) => <UnrealizedProfit exit={row.original} />,
    },
    {
      id: "cutPrice",
      header: "Cut Below",
      accessorFn: (row) => row.cutPrice,
      cell: ({ row }) => (
        <span className="tabular-nums">
          {abbreviateNumber(row.original.cutPrice)}
        </span>
      ),
    },
    {
      id: "actions",
      header: "",
      accessorFn: () => "",
      cell: ({ row }) => <ExitButton exit={row.original} {...actions} />,
    },
  ];
}
