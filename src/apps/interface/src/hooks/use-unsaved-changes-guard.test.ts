import { renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { confirmLeave, useUnsavedChangesGuard } from "./use-unsaved-changes-guard";

function dispatchBeforeUnload(): Event {
  const event = new Event("beforeunload", { cancelable: true });
  window.dispatchEvent(event);
  return event;
}

describe("useUnsavedChangesGuard", () => {
  it("does not block unload when clean", () => {
    renderHook(() => useUnsavedChangesGuard(false));

    expect(dispatchBeforeUnload().defaultPrevented).toBe(false);
  });

  it("blocks unload while dirty", () => {
    renderHook(() => useUnsavedChangesGuard(true));

    expect(dispatchBeforeUnload().defaultPrevented).toBe(true);
  });

  it("stops blocking once changes are saved", () => {
    const { rerender } = renderHook(
      ({ isDirty }) => useUnsavedChangesGuard(isDirty),
      { initialProps: { isDirty: true } },
    );

    rerender({ isDirty: false });

    expect(dispatchBeforeUnload().defaultPrevented).toBe(false);
  });

  it("stops blocking after unmount", () => {
    const { unmount } = renderHook(() => useUnsavedChangesGuard(true));

    unmount();

    expect(dispatchBeforeUnload().defaultPrevented).toBe(false);
  });
});

describe("confirmLeave", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("does not ask when nothing is unsaved", () => {
    const confirm = vi.spyOn(window, "confirm");
    renderHook(() => useUnsavedChangesGuard(false));

    expect(confirmLeave()).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
  });

  it.each([true, false])("returns the answer while dirty (%s)", (answer) => {
    vi.spyOn(window, "confirm").mockReturnValue(answer);
    renderHook(() => useUnsavedChangesGuard(true));

    expect(confirmLeave()).toBe(answer);
  });

  it("keeps asking until every editor is clean", () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    const first = renderHook(() => useUnsavedChangesGuard(true));
    const second = renderHook(() => useUnsavedChangesGuard(true));

    first.unmount();
    expect(confirmLeave()).toBe(false);

    second.unmount();
    expect(confirmLeave()).toBe(true);
    expect(confirm).toHaveBeenCalledTimes(1);
  });
});
