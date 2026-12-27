import { Badge } from "@/components/ui/badge";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { type BacktestConcentration } from "@/app/(plutus)/_api/plutus";
import { StatCard } from "./stat-card";

function formatPercent(fraction: number, digits: number) {
  return `${(fraction * 100).toFixed(digits)}%`;
}

/** How much of the result depends on its single most profitable symbol. */
export function BacktestConcentrationCard({
  concentration,
}: {
  concentration: BacktestConcentration;
}) {
  const {
    symbolsTraded,
    topSymbolName,
    topSymbolProfitShare,
    returnPercentExcludingTopSymbol,
    isConcentrated,
  } = concentration;

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          Concentration
          {isConcentrated && (
            <Badge className="bg-amber-100 text-amber-700 dark:bg-amber-900/30 dark:text-amber-400 border-transparent">
              Concentrated
            </Badge>
          )}
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {isConcentrated && topSymbolProfitShare != null && (
          <p className="text-sm text-muted-foreground">
            {`${formatPercent(topSymbolProfitShare, 0)} of the profit came from ${topSymbolName}. Without it the return is ${formatPercent(returnPercentExcludingTopSymbol, 2)}.`}
          </p>
        )}
        <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
          <StatCard label="Symbols Traded" value={symbolsTraded.toString()} />
          <StatCard label="Top Symbol" value={topSymbolName ?? "-"} />
          <StatCard
            label="Top Symbol Profit Share"
            value={
              topSymbolProfitShare != null
                ? formatPercent(topSymbolProfitShare, 1)
                : "-"
            }
          />
          <StatCard
            label="Return excl. Top Symbol"
            value={formatPercent(returnPercentExcludingTopSymbol, 2)}
          />
        </div>
      </CardContent>
    </Card>
  );
}
