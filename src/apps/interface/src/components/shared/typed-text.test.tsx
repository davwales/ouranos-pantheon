import { act, render } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { TypedText } from "./typed-text";

function typed(container: HTMLElement) {
  return container.querySelector('[data-slot="typed-text"]')?.textContent;
}

describe("TypedText", () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it("shows the text it first renders with at once", () => {
    const { container } = render(<TypedText text="Trip planning" />);

    expect(container.textContent).toBe("Trip planning");
    expect(typed(container)).toBeUndefined();
  });

  it("types a changed text in one character at a time", () => {
    const { container, rerender } = render(<TypedText text="hello there" />);

    rerender(<TypedText text="Trip" />);
    expect(typed(container)).toBe("T");

    act(() => vi.advanceTimersByTime(24));
    expect(typed(container)).toBe("Tr");

    act(() => vi.advanceTimersByTime(24 * 2));
    expect(container.textContent).toBe("Trip");
    expect(typed(container)).toBeUndefined();
  });

  it("keeps the whole text available to assistive technology while typing", () => {
    const { container, rerender } = render(<TypedText text="hello there" />);

    rerender(<TypedText text="Trip planning" />);

    expect(container.querySelector(".sr-only")?.textContent).toBe("Trip planning");
    expect(
      container.querySelector('[data-slot="typed-text"]')?.getAttribute("aria-hidden"),
    ).toBe("true");
  });

  it("starts over when the text changes again mid-way", () => {
    const { container, rerender } = render(<TypedText text="hello there" />);

    rerender(<TypedText text="Trip planning" />);
    act(() => vi.advanceTimersByTime(24 * 4));
    rerender(<TypedText text="Weekend in Lisbon" />);

    expect(typed(container)).toBe("W");
  });

  it("never splits an emoji", () => {
    const { container, rerender } = render(<TypedText text="hello there" />);

    rerender(<TypedText text="🎉 Party" />);

    expect(typed(container)).toBe("🎉");
  });

  it("shows a changed text at once when reduced motion is preferred", () => {
    vi.stubGlobal(
      "matchMedia",
      vi.fn().mockReturnValue({ matches: true }),
    );
    const { container, rerender } = render(<TypedText text="hello there" />);

    rerender(<TypedText text="Trip planning" />);

    expect(container.textContent).toBe("Trip planning");
    expect(typed(container)).toBeUndefined();
  });
});
