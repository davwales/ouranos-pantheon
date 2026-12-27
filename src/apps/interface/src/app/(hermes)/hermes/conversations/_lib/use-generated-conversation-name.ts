"use client";

import { useCallback, useEffect, useSyncExternalStore } from "react";

import { hermesApi } from "@/app/(hermes)/_api/hermes";

/**
 * Naming requests still in flight, by conversation. Saving a chat navigates to the conversation's
 * page, so the request outlives the component that started it and the page that shows the name
 * has to be able to find it.
 */
const pendingNames = new Map<string, Promise<string | undefined>>();

const listeners = new Set<() => void>();

function notifyListeners(): void {
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

/**
 * Asks the gateway to title a conversation, joining the request already in flight for it if there
 * is one. Resolves to the generated name, or to undefined when the conversation kept the name it
 * had, which is why a failure needs no handling.
 */
export function requestConversationName(
  conversationId: string,
): Promise<string | undefined> {
  const inFlight = pendingNames.get(conversationId);
  if (inFlight) return inFlight;

  const pending = hermesApi
    .generateConversationName(conversationId)
    .then((result) => (result.isGenerated ? result.name : undefined))
    .catch((error) => {
      console.error("Failed to generate a conversation name:", error);
      return undefined;
    });

  pendingNames.set(conversationId, pending);
  notifyListeners();
  void pending.finally(() => {
    pendingNames.delete(conversationId);
    notifyListeners();
  });

  return pending;
}

type ConversationNaming = {
  /** True while a name is being generated for the conversation. */
  isNaming: boolean;
  /** Generates a new name on demand; resolves to false when the conversation kept its name. */
  generateName: () => Promise<boolean>;
};

/**
 * Reports the name the gateway generates for a conversation, whether the request was made when it
 * was saved or on demand through `generateName`.
 */
export function useGeneratedConversationName(
  conversationId: string,
  onNamed: (name: string) => void,
): ConversationNaming {
  const pending = useSyncExternalStore(
    subscribe,
    () => pendingNames.get(conversationId),
    () => undefined,
  );

  useEffect(() => {
    if (!pending) return;

    let cancelled = false;
    void pending.then((name) => {
      if (!cancelled && name) onNamed(name);
    });

    return () => {
      cancelled = true;
    };
  }, [pending, onNamed]);

  const generateName = useCallback(
    async () => (await requestConversationName(conversationId)) !== undefined,
    [conversationId],
  );

  return { isNaming: pending !== undefined, generateName };
}
