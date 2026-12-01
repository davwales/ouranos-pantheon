import { CircleSlash } from "lucide-react";

export function ToolLimitBlock({ rounds }: { rounds: number }) {
  return (
    <p className="flex items-center gap-2 text-xs text-muted-foreground">
      <span className="flex size-4 items-center justify-center">
        <CircleSlash aria-hidden className="size-3.5" />
      </span>
      Stopped after {rounds} tool {rounds === 1 ? "round" : "rounds"}
    </p>
  );
}
