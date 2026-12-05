import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { ChevronLeft, ChevronRight } from "lucide-react";

/**
 * Steps through the alternatives at one place in a conversation, e.g. the replies a message got
 * each time it was retried. Unlike the message's actions it is always visible, as it is the only
 * sign that the alternatives exist.
 */
export function BranchSwitcher({
  position,
  count,
  disabled = false,
  onPrevious,
  onNext,
  className,
  ...props
}: React.ComponentProps<"div"> & {
  /** The shown alternative, counted from 1. */
  position: number;
  count: number;
  disabled?: boolean;
  onPrevious: () => void;
  onNext: () => void;
}) {
  return (
    <div
      role="group"
      aria-label="Branches"
      className={cn("flex items-center text-xs text-muted-foreground", className)}
      {...props}
    >
      <Button
        type="button"
        variant="ghost"
        size="icon-sm"
        aria-label="Previous branch"
        title="Previous branch"
        disabled={disabled || position <= 1}
        onClick={onPrevious}
      >
        <ChevronLeft aria-hidden />
      </Button>
      <span className="tabular-nums" aria-label={`Branch ${position} of ${count}`}>
        {position}/{count}
      </span>
      <Button
        type="button"
        variant="ghost"
        size="icon-sm"
        aria-label="Next branch"
        title="Next branch"
        disabled={disabled || position >= count}
        onClick={onNext}
      >
        <ChevronRight aria-hidden />
      </Button>
    </div>
  );
}
