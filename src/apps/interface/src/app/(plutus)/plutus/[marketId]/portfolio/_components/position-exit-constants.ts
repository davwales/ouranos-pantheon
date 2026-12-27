import { type ExitAction } from "@/app/(plutus)/_api/plutus-types";

type ExitActionStyle = {
  label: string;
  hint: string;
  className: string;
};

/** Keyed in the order the server lists them: what needs attention first. */
export const EXIT_ACTIONS: Record<ExitAction, ExitActionStyle> = {
  Cut: {
    label: "Cut",
    hint: "Fell past its cut price: sell now at a price that clears quickly",
    className:
      "bg-red-500/15 text-red-700 dark:bg-red-500/20 dark:text-red-300",
  },
  Sell: {
    label: "Sell",
    hint: "List near the top of what buyers recently paid",
    className:
      "bg-green-500/15 text-green-700 dark:bg-green-500/20 dark:text-green-300",
  },
  Hold: {
    label: "Hold",
    hint: "Below break-even but not due for a cut: list at break-even and wait",
    className:
      "bg-amber-500/15 text-amber-700 dark:bg-amber-500/20 dark:text-amber-300",
  },
  NoPrice: {
    label: "No price",
    hint: "Too few recent trades to price it",
    className: "bg-muted text-muted-foreground",
  },
};
