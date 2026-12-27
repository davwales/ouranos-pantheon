import { Typography } from "@/components/shared/typography";
import {
  type BacktestDetail,
  type BacktestResults,
  type StrategyDetail,
} from "@/app/(plutus)/_api/plutus";
import { BacktestConcentrationCard } from "./backtest-concentration-card";
import { BacktestMetricsGrid } from "./backtest-metrics-grid";
import { BacktestPositionsTable } from "./backtest-positions-table";
import { BacktestResultHeader } from "./backtest-result-header";
import { BacktestStatisticsGrid } from "./backtest-statistics-grid";
import { OptimizedConfigurationCard } from "./optimized-configuration-card";

type CompletedBacktestViewProps = {
  backtest: BacktestDetail;
  results: BacktestResults;
  marketId: string;
  strategy: StrategyDetail | undefined;
  isApplyingConfig: boolean;
  onRefresh: () => void;
  onRunAgain: () => void;
  onApplyToStrategy?: () => void;
};

/** Results dashboard for a completed backtest or optimization. */
export function CompletedBacktestView({
  backtest,
  results,
  marketId,
  strategy,
  isApplyingConfig,
  onRefresh,
  onRunAgain,
  onApplyToStrategy,
}: CompletedBacktestViewProps) {
  return (
    <>
      <BacktestResultHeader
        backtest={backtest}
        marketId={marketId}
        strategy={strategy}
        onRefresh={onRefresh}
        onRunAgain={onRunAgain}
      />

      {backtest.kind === "Optimization" && (
        <>
          <OptimizedConfigurationCard
            results={results}
            isApplying={isApplyingConfig}
            onApplyToStrategy={onApplyToStrategy}
          />
          <Typography variant="muted">
            The metrics and positions below are in-sample: they cover the
            period the search was fitted to, so they flatter the result.
          </Typography>
        </>
      )}

      <BacktestMetricsGrid results={results} />

      {backtest.concentration != null && (
        <BacktestConcentrationCard concentration={backtest.concentration} />
      )}

      <BacktestStatisticsGrid results={results} />

      {backtest.positions && backtest.positions.length > 0 && (
        <BacktestPositionsTable positions={backtest.positions} />
      )}
    </>
  );
}
