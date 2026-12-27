import { abbreviateNumber } from "@/components/shared/pretty-number/abbreviate-number";
import {
  type ExitAction,
  type GetPositionExitsResponse,
} from "@/app/(plutus)/_api/plutus";
import { EXIT_ACTIONS } from "./position-exit-constants";

export function PositionExitSummary({
  exits,
  stopLoss,
  graceDays,
}: GetPositionExitsResponse) {
  const counts = (Object.keys(EXIT_ACTIONS) as ExitAction[])
    .map((action) => ({
      label: EXIT_ACTIONS[action].label.toLowerCase(),
      count: exits.filter((e) => e.action === action).length,
    }))
    .filter((c) => c.count > 0)
    .map((c) => `${c.count} ${c.label}`);
  const profit = exits.reduce((sum, e) => sum + (e.unrealizedProfit ?? 0), 0);

  return (
    <p className="text-sm text-muted-foreground">
      {counts.join(" · ")} · {abbreviateNumber(profit)} unrealized after tax ·
      cut when the market is {Number((stopLoss * 100).toFixed(1))}% below cost
      after {graceDays} days
    </p>
  );
}
