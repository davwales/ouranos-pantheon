import { act, renderHook } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { hermesApi } from "@/app/(hermes)/_api/hermes";

import {
  requestConversationName,
  useGeneratedConversationName,
} from "./use-generated-conversation-name";

type NameResult = Awaited<ReturnType<typeof hermesApi.generateConversationName>>;

function deferredName() {
  let resolve!: (result: NameResult) => void;
  let reject!: (error: Error) => void;
  const promise = new Promise<NameResult>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  vi.spyOn(hermesApi, "generateConversationName").mockReturnValue(promise);
  return { resolve, reject };
}

describe("useGeneratedConversationName", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("reports the name generated for a conversation saved before the page mounted", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();

    requestConversationName("c1");
    renderHook(() => useGeneratedConversationName("c1", onNamed));
    expect(onNamed).not.toHaveBeenCalled();

    await act(async () =>
      resolve({ id: "c1", name: "Trip planning", isGenerated: true }),
    );

    expect(hermesApi.generateConversationName).toHaveBeenCalledWith("c1");
    expect(onNamed).toHaveBeenCalledExactlyOnceWith("Trip planning");
  });

  it("picks the request up when the conversation is saved on the page itself", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();
    const { rerender } = renderHook(
      ({ id }) => useGeneratedConversationName(id, onNamed),
      { initialProps: { id: "shared" } },
    );

    requestConversationName("c2");
    rerender({ id: "c2" });
    await act(async () =>
      resolve({ id: "c2", name: "Trip planning", isGenerated: true }),
    );

    expect(onNamed).toHaveBeenCalledExactlyOnceWith("Trip planning");
  });

  it("does nothing for a conversation that has no naming request", () => {
    const generate = vi.spyOn(hermesApi, "generateConversationName");
    const onNamed = vi.fn();

    renderHook(() => useGeneratedConversationName("c3", onNamed));

    expect(generate).not.toHaveBeenCalled();
    expect(onNamed).not.toHaveBeenCalled();
  });

  it("keeps the saved name when naming fails", async () => {
    const { reject } = deferredName();
    vi.spyOn(console, "error").mockImplementation(() => {});
    const onNamed = vi.fn();

    requestConversationName("c4");
    renderHook(() => useGeneratedConversationName("c4", onNamed));
    await act(async () => reject(new Error("offline")));

    expect(onNamed).not.toHaveBeenCalled();
  });

  it("does not report to a page that was left before the name arrived", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();

    requestConversationName("c5");
    const { unmount } = renderHook(() =>
      useGeneratedConversationName("c5", onNamed),
    );
    unmount();
    await act(async () =>
      resolve({ id: "c5", name: "Trip planning", isGenerated: true }),
    );

    expect(onNamed).not.toHaveBeenCalled();
  });

  it("generates a name on demand and reports it", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();
    const { result } = renderHook(() =>
      useGeneratedConversationName("c6", onNamed),
    );
    expect(result.current.isNaming).toBe(false);

    let generated!: Promise<boolean>;
    act(() => {
      generated = result.current.generateName();
    });
    expect(result.current.isNaming).toBe(true);

    await act(async () =>
      resolve({ id: "c6", name: "Trip planning", isGenerated: true }),
    );

    expect(await generated).toBe(true);
    expect(result.current.isNaming).toBe(false);
    expect(onNamed).toHaveBeenCalledExactlyOnceWith("Trip planning");
  });

  it("reports an on-demand name that was not generated as kept", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();
    const { result } = renderHook(() =>
      useGeneratedConversationName("c7", onNamed),
    );

    let generated!: Promise<boolean>;
    act(() => {
      generated = result.current.generateName();
    });
    await act(async () =>
      resolve({ id: "c7", name: "New Conversation", isGenerated: false }),
    );

    expect(await generated).toBe(false);
    expect(result.current.isNaming).toBe(false);
    expect(onNamed).not.toHaveBeenCalled();
  });

  it("joins the request already in flight instead of starting another", async () => {
    const { resolve } = deferredName();
    const onNamed = vi.fn();
    const { result } = renderHook(() =>
      useGeneratedConversationName("c8", onNamed),
    );

    act(() => {
      void result.current.generateName();
      void result.current.generateName();
    });
    await act(async () =>
      resolve({ id: "c8", name: "Trip planning", isGenerated: true }),
    );

    expect(hermesApi.generateConversationName).toHaveBeenCalledOnce();
    expect(onNamed).toHaveBeenCalledExactlyOnceWith("Trip planning");
  });
});
