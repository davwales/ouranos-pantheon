import type { FolderSummary } from "@/app/(hermes)/_api/hermes-types";

export type ConversationFolder = FolderSummary & {
  children: ConversationFolder[];
  depth: number;
};
