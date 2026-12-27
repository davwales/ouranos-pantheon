"use client";

import { useEffect } from "react";

let dirtyEditorCount = 0;

/**
 * Asks before an in-app navigation drops unsaved edits. The browser's own prompt only covers
 * leaving or reloading the app.
 */
export function confirmLeave(): boolean {
  return (
    dirtyEditorCount === 0 ||
    window.confirm("You have unsaved changes. Leave without saving them?")
  );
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
    window.addEventListener("beforeunload", handleBeforeUnload);
    return () => {
      dirtyEditorCount -= 1;
      window.removeEventListener("beforeunload", handleBeforeUnload);
    };
  }, [isDirty]);
}
