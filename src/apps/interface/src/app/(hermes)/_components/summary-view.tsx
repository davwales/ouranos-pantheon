"use client";

import { Loader2, Minimize2 } from "lucide-react";

export type SummaryViewProps = {
  content: string;
  isCompacting: boolean;
};

export default function SummaryView({ content, isCompacting }: SummaryViewProps) {
  if (isCompacting && content === "") {
    return (
      <div className="flex items-center gap-1.5 mx-2 my-4 text-xs text-muted-foreground">
        <Loader2 className="h-3 w-3 animate-spin" />
        <span>Compacting…</span>
      </div>
    );
  }

  if (isCompacting && content !== "") {
    return null;
  }

  if (!isCompacting && content !== "") {
    return (
      <div className="flex items-center gap-3 mx-2 my-4">
        <div className="flex-1 h-px bg-border" />
        <div className="flex items-center gap-1.5 text-xs text-muted-foreground shrink-0">
          <Minimize2 className="h-3 w-3" />
          <span>Conversation compacted</span>
        </div>
        <div className="flex-1 h-px bg-border" />
      </div>
    );
  }

  return null;
}
