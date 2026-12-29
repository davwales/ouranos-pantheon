import { renderHook } from "@testing-library/react";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";
import {
  confirmLeave,
  guardHistoryNavigation,
  useUnsavedChangesGuard,
} from "./use-unsaved-changes-guard";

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

describe("Back and Forward", () => {
  const routerListener = vi.fn();

  beforeAll(() => {
    guardHistoryNavigation();
  });

  function moveTo(index: number) {
    vi.stubGlobal("navigation", { currentEntry: { index } });
    window.dispatchEvent(new PopStateEvent("popstate"));
  }

  beforeEach(() => {
    vi.stubGlobal("navigation", { currentEntry: { index: 3 } });
    window.addEventListener("popstate", routerListener);
  });

  afterEach(() => {
    window.removeEventListener("popstate", routerListener);
    routerListener.mockReset();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it.each([
    { direction: "Back", index: 2, delta: 1 },
    { direction: "Forward", index: 4, delta: -1 },
  ])("returns to the editor when leaving with $direction is declined", ({ index, delta }) => {
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const go = vi.spyOn(window.history, "go").mockReturnValue();
    renderHook(() => useUnsavedChangesGuard(true));

    moveTo(index);
    moveTo(3);

    expect(go).toHaveBeenCalledExactlyOnceWith(delta);
    expect(window.confirm).toHaveBeenCalledTimes(1);
    expect(routerListener).not.toHaveBeenCalled();
  });

  it("assumes Back when the browser has no Navigation API", () => {
    vi.unstubAllGlobals();
    vi.spyOn(window, "confirm").mockReturnValue(false);
    const go = vi.spyOn(window.history, "go").mockReturnValue();
    renderHook(() => useUnsavedChangesGuard(true));

    window.dispatchEvent(new PopStateEvent("popstate"));
    window.dispatchEvent(new PopStateEvent("popstate"));

    expect(go).toHaveBeenCalledExactlyOnceWith(1);
  });

  it("lets the router handle it when leaving is confirmed", () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const go = vi.spyOn(window.history, "go").mockReturnValue();
    renderHook(() => useUnsavedChangesGuard(true));

    moveTo(2);

    expect(go).not.toHaveBeenCalled();
    expect(routerListener).toHaveBeenCalledTimes(1);
  });

  it("does not ask once the changes are saved", () => {
    const confirm = vi.spyOn(window, "confirm");
    const { rerender } = renderHook(
      ({ isDirty }) => useUnsavedChangesGuard(isDirty),
      { initialProps: { isDirty: true } },
    );
    rerender({ isDirty: false });

    moveTo(2);

    expect(confirm).not.toHaveBeenCalled();
    expect(routerListener).toHaveBeenCalledTimes(1);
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
