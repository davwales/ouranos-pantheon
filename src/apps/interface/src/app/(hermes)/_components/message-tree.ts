import { type MessageInput } from "@/app/(hermes)/_api/hermes-types";

/**
 * A conversation's messages on every branch, in the order they were written (so a message always
 * comes after its parent), and the branch being shown: the path from a first message to `leafId`.
 */
export type MessageTree = {
  all: MessageInput[];
  leafId: string | null;
};

export const EMPTY_TREE: MessageTree = { all: [], leafId: null };

/** The shown branch, first message first. */
export function branchOf({ all, leafId }: MessageTree): MessageInput[] {
  const byId = new Map(all.map((message) => [message.id, message]));
  const branch: MessageInput[] = [];
  for (
    let message = leafId ? byId.get(leafId) : undefined;
    message;
    message = message.parentId ? byId.get(message.parentId) : undefined
  ) {
    branch.unshift(message);
  }
  return branch;
}

/** The alternatives at a message's place in the conversation, itself included. */
export function siblingsOf(all: MessageInput[], message: MessageInput): MessageInput[] {
  return all.filter((other) => other.parentId === message.parentId);
}

/** The end of the branch through a message, taking the newest alternative at every fork. */
export function latestLeafOf(all: MessageInput[], id: string | null): string | null {
  let leafId = id;
  while (true) {
    const parentId = leafId;
    const child = all.findLast((message) => message.parentId === parentId);
    if (!child) {
      return leafId;
    }
    leafId = child.id;
  }
}

/** Adds a message to the end of the shown branch. */
export function append(tree: MessageTree, message: Omit<MessageInput, "parentId">): MessageTree {
  return { all: [...tree.all, { ...message, parentId: tree.leafId }], leafId: message.id };
}

export function update(tree: MessageTree, id: string, changes: Partial<MessageInput>): MessageTree {
  return {
    ...tree,
    all: tree.all.map((message) => (message.id === id ? { ...message, ...changes } : message)),
  };
}

/**
 * Removes a message and everything that follows it on any branch. If that was being shown, the
 * newest alternative to the message is shown instead, or the conversation up to where it was.
 */
export function prune(tree: MessageTree, id: string): MessageTree {
  const removed = new Set([id]);
  for (const message of tree.all) {
    if (message.parentId && removed.has(message.parentId)) {
      removed.add(message.id);
    }
  }

  return without(tree, removed);
}

/** Removes one message, leaving what followed it to follow its parent. */
export function splice(tree: MessageTree, id: string): MessageTree {
  const parentId = tree.all.find((message) => message.id === id)?.parentId ?? null;
  const all = tree.all.map((message) =>
    message.parentId === id ? { ...message, parentId } : message,
  );

  return without({ ...tree, all }, new Set([id]));
}

function without(tree: MessageTree, removed: Set<string>): MessageTree {
  const parentId = tree.all.find((message) => removed.has(message.id))?.parentId ?? null;
  const all = tree.all.filter((message) => !removed.has(message.id));

  return {
    all,
    leafId: tree.leafId && removed.has(tree.leafId) ? latestLeafOf(all, parentId) : tree.leafId,
  };
}
