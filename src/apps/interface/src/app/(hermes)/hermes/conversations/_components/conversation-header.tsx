"use client";

import { MoveToFolderDropdown } from "@/app/(hermes)/hermes/conversations/_components/move-to-folder-dropdown";
import { TypedText } from "@/components/shared/typed-text";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { Sparkles } from "lucide-react";
import { type ConversationFolder } from "./folder-types";

type ConversationHeaderProps = {
  name: string;
  folders: ConversationFolder[];
  currentFolderId: string | null;
  onMove?: (folderId: string | null) => Promise<void>;
  onGenerateName?: () => void;
  isNaming?: boolean;
  /** The last on-demand naming left the name as it was. */
  hasNamingFailed?: boolean;
};

export function ConversationHeader({
  name,
  folders,
  currentFolderId,
  onMove,
  onGenerateName,
  isNaming = false,
  hasNamingFailed = false,
}: ConversationHeaderProps) {
  return (
    <div className="flex items-center justify-between gap-2 m-4 mb-0">
      <div className="flex min-w-0 items-center gap-1">
        <h1
          className={cn(
            "text-lg font-semibold truncate",
            isNaming && "text-shimmer",
          )}
        >
          <TypedText text={name} />
        </h1>
        {onGenerateName && (
          <Button
            variant="ghost"
            size="icon-sm"
            className="shrink-0 text-muted-foreground"
            disabled={isNaming}
            onClick={onGenerateName}
            aria-label="Generate a name"
            title="Generate a name"
          >
            <Sparkles className={cn("h-4 w-4", isNaming && "animate-pulse")} />
          </Button>
        )}
        {hasNamingFailed && !isNaming && (
          <span role="status" className="shrink-0 text-xs text-muted-foreground">
            Couldn’t generate a name
          </span>
        )}
      </div>
      {onMove && (
        <MoveToFolderDropdown
          folders={folders}
          currentFolderId={currentFolderId}
          onMove={onMove}
        />
      )}
    </div>
  );
}
