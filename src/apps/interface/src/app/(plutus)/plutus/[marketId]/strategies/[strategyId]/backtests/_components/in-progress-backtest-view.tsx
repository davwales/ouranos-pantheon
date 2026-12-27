import { Typography } from "@/components/shared/typography";
import { Button } from "@/components/ui/button";
import { Progress } from "@/components/ui/progress";
import { BacktestStatus } from "@/app/(plutus)/_api/plutus";
import { X } from "lucide-react";

type InProgressBacktestViewProps = {
  status: BacktestStatus;
  progressPercent: number;
  progressMessage: string;
  onCancel?: () => void;
  isCancelling?: boolean;
};

export function InProgressBacktestView({
  status,
  progressPercent,
  progressMessage,
  onCancel,
  isCancelling = false,
}: InProgressBacktestViewProps) {
  const isPending = status === "Pending";

  return (
    <div className="flex flex-col items-center justify-center py-16 text-muted-foreground">
      <div className="w-full max-w-md space-y-6">
        <div className="flex flex-col items-center space-y-3">
          {!isPending && (
            <Progress value={progressPercent} className="w-full" />
          )}
          {isPending && (
            <div className="flex items-center gap-2">
              <div className="h-2 w-2 animate-pulse rounded-full bg-muted-foreground" />
              <div
                className="h-2 w-2 animate-pulse rounded-full bg-muted-foreground"
                style={{ animationDelay: "0.2s" }}
              />
              <div
                className="h-2 w-2 animate-pulse rounded-full bg-muted-foreground"
                style={{ animationDelay: "0.4s" }}
              />
            </div>
          )}
          <Typography variant="h3">
            {isPending ? "Backtest is pending..." : "Backtest is running..."}
          </Typography>
          <p className="text-sm text-center">{progressMessage}</p>
          {!isPending && (
            <p className="text-xs text-muted-foreground">
              {progressPercent}% complete
            </p>
          )}
          {isPending && (
            <p className="text-xs text-muted-foreground">
              This page will update automatically
            </p>
          )}
        </div>
        {onCancel && (
          <div className="flex justify-center">
            <Button
              onClick={onCancel}
              disabled={isCancelling}
              variant="outline"
              size="sm"
            >
              <X className="w-4 h-4 mr-2" />
              {isCancelling ? "Cancelling..." : "Cancel Backtest"}
            </Button>
          </div>
        )}
      </div>
    </div>
  );
}
