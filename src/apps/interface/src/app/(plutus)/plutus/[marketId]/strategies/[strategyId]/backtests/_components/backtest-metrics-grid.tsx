import { BacktestResults } from "@/app/(plutus)/_api/plutus";
import { ResultCard } from "./result-card";

export function BacktestMetricsGrid({ results }: { results: BacktestResults }) {
  return (
    <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
      <ResultCard
        label="Total Return %"
        value={`${(results.totalReturnPercent * 100).toFixed(2)}%`}
        color={
          results.totalReturnPercent >= 0
            ? "text-green-600 dark:text-green-400"
            : "text-red-600 dark:text-red-400"
        }
      />
      <ResultCard
        label="CAGR"
        value={
          results.cagr != null ? `${(results.cagr * 100).toFixed(2)}%` : "-"
        }
      />
      <ResultCard label="Sharpe Ratio" value={results.sharpeRatio.toFixed(2)} />
      <ResultCard
        label="Sortino Ratio"
        value={results.sortinoRatio?.toFixed(2) ?? "-"}
      />
      <ResultCard
        label="Calmar Ratio"
        value={results.calmarRatio?.toFixed(2) ?? "-"}
      />
      <ResultCard
        label="Win Rate"
        value={`${(results.winRate * 100).toFixed(1)}%`}
      />
      <ResultCard
        label="Max Drawdown %"
        value={`${(results.maxDrawdownPercent * 100).toFixed(2)}%`}
        color="text-red-600 dark:text-red-400"
      />
      <ResultCard
        label="Profit Factor"
        value={results.profitFactor?.toFixed(2) ?? "-"}
      />
    </div>
  );
}
