"use client";

import { useEffect } from "react";

import { hermesApi } from "@/lib/api/hermes";

/**
 * Naming requests still in flight, by conversation. Saving a chat navigates to the conversation's
 * page, so the request outlives the component that started it and the page that shows the name
 * has to be able to find it.
 */
const pendingNames = new Map<string, Promise<string | undefined>>();

/**
 * Asks the gateway to title a conversation that was just saved without a name. It carries a name
 * taken from its first message until the title arrives, so a failure needs no handling.
 */
export function requestConversationName(conversationId: string): void {
  const pending = hermesApi
    .generateConversationName(conversationId)
    .then((result) => result.name)
    .catch((error) => {
      console.error("Failed to generate a conversation name:", error);
      return undefined;
    })
    .finally(() => {
      if (pendingNames.get(conversationId) === pending) {
        pendingNames.delete(conversationId);
      }
    });

  pendingNames.set(conversationId, pending);
}

/** Reports the name of a just-saved conversation once the gateway has generated it. */
export function useGeneratedConversationName(
  conversationId: string,
  onNamed: (name: string) => void,
): void {
  useEffect(() => {
    const pending = pendingNames.get(conversationId);
    if (!pending) return;

    let cancelled = false;
    void pending.then((name) => {
      if (!cancelled && name) onNamed(name);
    });

    return () => {
      cancelled = true;
    };
  }, [conversationId, onNamed]);
}
