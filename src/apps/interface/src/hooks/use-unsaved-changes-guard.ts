"use client";

import { useEffect } from "react";

let dirtyEditorCount = 0;
let guardedEntryIndex: number | undefined;
let isReturningToEditor = false;

/**
 * Asks before an in-app navigation drops unsaved edits. The browser's own prompt only covers
 * leaving or reloading the app.
 */
export function confirmLeave(
  question = "You have unsaved changes. Leave without saving them?",
): boolean {
  return dirtyEditorCount === 0 || window.confirm(question);
}

// Older browsers have no Navigation API, despite what the DOM types say.
function currentEntryIndex(): number | undefined {
  return "navigation" in window
    ? window.navigation.currentEntry?.index
    : undefined;
}

// The browser has already moved when this runs, so staying in the editor means hiding the event
// from the router and moving back.
function handlePopState(event: PopStateEvent) {
  if (isReturningToEditor) {
    isReturningToEditor = false;
    event.stopImmediatePropagation();
    return;
  }

  if (confirmLeave()) {
    return;
  }

  event.stopImmediatePropagation();
  isReturningToEditor = true;
  const index = currentEntryIndex();
  window.history.go(
    index === undefined || guardedEntryIndex === undefined
      ? // The direction is unknown then; it is nearly always Back.
        1
      : guardedEntryIndex - index,
  );
}

/**
 * Asks before Back or Forward drops unsaved edits. Must run before the router starts: listeners on
 * `window` run in the order they were added, and the router's would close the editor first.
 */
export function guardHistoryNavigation() {
  window.addEventListener("popstate", handlePopState);
}

export function useUnsavedChangesGuard(isDirty: boolean) {
  useEffect(() => {
    if (!isDirty) {
      return;
    }

    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      // Safari and older Chromium only prompt when returnValue is set.
      event.returnValue = "";
    };

    dirtyEditorCount += 1;
    if (dirtyEditorCount === 1) {
      guardedEntryIndex = currentEntryIndex();
    }
    window.addEventListener("beforeunload", handleBeforeUnload);
    return () => {
      dirtyEditorCount -= 1;
      window.removeEventListener("beforeunload", handleBeforeUnload);
    };
  }, [isDirty]);
}
