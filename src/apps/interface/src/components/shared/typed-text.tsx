"use client";

import { useState } from "react";

import useInterval from "@/hooks/use-interval";

const CHARACTER_INTERVAL_MS = 24;

function prefersReducedMotion(): boolean {
  return (
    typeof window !== "undefined" &&
    Boolean(window.matchMedia?.("(prefers-reduced-motion: reduce)").matches)
  );
}

/**
 * Text that types itself in when it changes. The text it first renders with appears at once, so
 * only a change the reader is there to see is animated.
 */
export function TypedText({ text }: { text: string }) {
  const [target, setTarget] = useState(text);
  const [typedCount, setTypedCount] = useState<number | null>(null);

  if (text !== target) {
    setTarget(text);
    setTypedCount(text && !prefersReducedMotion() ? 1 : null);
  }

  // Split by code point, so an emoji is never shown as half of a surrogate pair.
  const characters = Array.from(text);
  const isTyping = typedCount !== null && typedCount < characters.length;

  useInterval(
    () => setTypedCount((count) => (count === null ? null : count + 1)),
    isTyping ? CHARACTER_INTERVAL_MS : null,
  );

  if (!isTyping) {
    return <>{text}</>;
  }

  return (
    <>
      <span className="sr-only">{text}</span>
      <span aria-hidden data-slot="typed-text">
        {characters.slice(0, typedCount).join("")}
        <span className="ml-px inline-block h-[1em] w-px animate-pulse bg-current align-[-0.125em]" />
      </span>
    </>
  );
}
