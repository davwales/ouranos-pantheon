import { ConfirmationButton } from "@/components/shared/confirmation-button";
import { Badge } from "@/components/ui/badge";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
import { type BacktestResults } from "@/app/(plutus)/_api/plutus";
import { ArrowRight } from "lucide-react";
import { ConfigGroup } from "../../../_components/config-group";
import { ConfigRow } from "../../../_components/config-row";
import { StrategyConfigurationView } from "../../../_components/strategy-configuration-view";

export function OptimizedConfigurationCard({
  results,
  isApplying,
  onApplyToStrategy,
}: {
  results: BacktestResults;
  isApplying?: boolean;
  onApplyToStrategy?: () => void;
}) {
  const outSample = results.outSampleResults;
  // Optimizations stored before losing winners stopped being offered still carry one.
  const configuration =
    results.totalReturn > 0 ? results.optimizedConfiguration : null;

  return (
    <Card>
      <CardHeader>
        <div className="flex items-start justify-between gap-4">
          <div>
            <CardTitle>
              {configuration
                ? "Optimized Configuration"
                : "No Profitable Configuration Found"}
            </CardTitle>
            <CardDescription>
              {configuration
                ? "These parameters were found by the genetic algorithm optimizer"
                : "The best configuration the search found lost money in-sample, so there is nothing to apply. The strategy keeps its current configuration."}
            </CardDescription>
          </div>
          {configuration && (
            <div className="flex flex-col items-end gap-2 shrink-0">
              <Badge
                className={
                  results.isValidated
                    ? "bg-green-100 text-green-700 dark:bg-green-900/30 dark:text-green-400 border-transparent"
                    : "bg-amber-100 text-amber-700 dark:bg-amber-900/30 dark:text-amber-400 border-transparent"
                }
              >
                {results.isValidated ? "Validated" : "Not Validated"}
              </Badge>
              {onApplyToStrategy && (
                <ConfirmationButton
                  title="Apply Optimized Configuration"
                  description="This overwrites the strategy's current configuration with the optimized one."
                  onConfirm={onApplyToStrategy}
                  confirmProps={{ children: "Apply", size: "lg" }}
                  disabled={isApplying}
                  size="sm"
                >
                  <ArrowRight className="w-4 h-4 mr-1" />
                  {isApplying ? "Applying..." : "Apply to Strategy"}
                </ConfirmationButton>
              )}
            </div>
          )}
        </div>
      </CardHeader>
      <CardContent>
        <div className="space-y-4">
          {outSample && (
            <ConfigGroup title="Held-Out Period (Out-of-Sample)">
              <ConfigRow
                label="Total Return %"
                value={`${(outSample.totalReturnPercent * 100).toFixed(2)}%`}
              />
              <ConfigRow
                label="Max Drawdown %"
                value={`${(outSample.maxDrawdownPercent * 100).toFixed(2)}%`}
              />
              <ConfigRow
                label="Sharpe Ratio"
                value={outSample.sharpeRatio.toFixed(2)}
              />
            </ConfigGroup>
          )}

          {configuration && (
            <StrategyConfigurationView configuration={configuration} />
          )}
        </div>
      </CardContent>
    </Card>
  );
}
