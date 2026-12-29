import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { RefreshCw } from "lucide-react";

export function RefreshButton({
  isRefreshing,
  onRefresh,
}: {
  isRefreshing: boolean;
  onRefresh: () => void;
}) {
  return (
    <Button
      type="button"
      variant="ghost"
      size="icon"
      aria-label="Refresh"
      disabled={isRefreshing}
      onClick={onRefresh}
    >
      <RefreshCw className={cn("size-6", isRefreshing && "animate-spin")} />
    </Button>
  );
}
