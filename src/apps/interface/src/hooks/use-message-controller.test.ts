import {
  toChatMessage,
  toMessageInput,
  useMessageController,
} from "@/hooks/use-message-controller";
import { hermesApi, streamCompletion, streamRun } from "@/lib/api/hermes";
import {
  type CompletionChunk,
  Role,
  type SavedConversation,
} from "@/lib/api/hermes-types";
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api/hermes", () => ({
  hermesApi: { getConversation: vi.fn(), stopRun: vi.fn() },
  streamCompletion: vi.fn(),
  streamCompact: vi.fn(),
  streamRun: vi.fn(),
}));

async function* events(
  items: CompletionChunk[],
  breakWith?: Error,
): AsyncGenerator<CompletionChunk> {
  for (const item of items) {
    yield item;
  }
  if (breakWith) {
    throw breakWith;
  }
}

function message(role: Role, content: string, sortOrder: number) {
  return { id: `m${sortOrder}`, role, content, sortOrder, parts: [] };
}

function saved(update: Partial<SavedConversation>): SavedConversation {
  return { messages: [], tokenUsage: null, hasActiveRun: false, ...update } as SavedConversation;
}

function renderController(params: { conversationId?: string; hasActiveRun?: boolean } = {}) {
  return renderHook(() =>
    useMessageController({
      initialMessages: [],
      initialTokenUsage: null,
      model: { modelIdentifier: "model", systemPrompt: "Prompt." },
      reasoningEffort: null,
      toolSetId: null,
      persona: { name: "Mira", description: "Kind" },
      activeTraits: [],
      activeLoras: [],
      ...params,
    }),
  );
}

function shown(result: { current: ReturnType<typeof useMessageController> }) {
  return result.current.messages.map(({ role, content }) => ({ role, content }));
}

describe("useMessageController", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("WhenASavedConversationSendsAMessage_ShouldSayWhereTheTurnIsSaved", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([{ $type: "content", content: "Hello" }, { $type: "done" }]),
    );
    const { result } = renderController({ conversationId: "c1" });

    // Act
    await act(() => result.current.addUserMessage("Hi"));

    // Assert
    expect(streamCompletion).toHaveBeenCalledWith(
      expect.objectContaining({ conversationId: "c1", messageCount: 1 }),
      expect.any(AbortSignal),
    );
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
  });

  it("WhenASavedConversationIsStopped_ShouldStopTheRunOnTheServer", async () => {
    // Arrange
    vi.mocked(hermesApi.stopRun).mockResolvedValue(undefined);
    const { result } = renderController({ conversationId: "c1" });

    // Act
    act(() => result.current.stop());

    // Assert
    expect(hermesApi.stopRun).toHaveBeenCalledWith("c1");
  });

  it("WhenAnUnsavedChatIsStopped_ShouldNotAskTheServer", () => {
    // Arrange
    const { result } = renderController();

    // Act
    act(() => result.current.stop());

    // Assert
    expect(hermesApi.stopRun).not.toHaveBeenCalled();
  });

  it("WhenAReplyIsRunningOnLoad_ShouldFollowItFromItsStart", async () => {
    // Arrange
    vi.mocked(hermesApi.getConversation).mockResolvedValue(
      saved({ messages: [message(Role.User, "Hi", 0)], hasActiveRun: true }),
    );
    vi.mocked(streamRun).mockReturnValueOnce(
      events([{ $type: "content", content: "Hello" }, { $type: "done" }]),
    );

    // Act
    const { result } = renderController({ conversationId: "c1", hasActiveRun: true });

    // Assert
    await waitFor(() =>
      expect(shown(result)).toEqual([
        { role: Role.User, content: "Hi" },
        { role: Role.Assistant, content: "Hello" },
      ]),
    );
    expect(streamRun).toHaveBeenCalledWith("c1", expect.any(AbortSignal));
    expect(result.current.isGenerating).toBe(false);
  });

  it("WhenTheConnectionDropsMidReply_ShouldPickTheRunUpAgain", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([{ $type: "content", content: "Hel" }], new TypeError("network error")),
    );
    vi.mocked(hermesApi.getConversation).mockResolvedValue(
      saved({ messages: [message(Role.User, "Hi", 0)], hasActiveRun: true }),
    );
    vi.mocked(streamRun).mockReturnValueOnce(
      events([{ $type: "content", content: "Hello" }, { $type: "done" }]),
    );
    const { result } = renderController({ conversationId: "c1" });

    // Act
    await act(() => result.current.addUserMessage("Hi"));

    // Assert
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
    expect(result.current.generationError).toBeNull();
  });

  it("WhenTheRunEndedWhileDisconnected_ShouldShowTheSavedReply", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([{ $type: "content", content: "Hel" }], new TypeError("network error")),
    );
    vi.mocked(hermesApi.getConversation).mockResolvedValue(
      saved({
        messages: [message(Role.User, "Hi", 0), message(Role.Assistant, "Hello", 1)],
      }),
    );
    const { result } = renderController({ conversationId: "c1" });

    // Act
    await act(() => result.current.addUserMessage("Hi"));

    // Assert
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
    expect(streamRun).not.toHaveBeenCalled();
  });

  it("WhenAReplyFailsBeforeItSaysAnything_ShouldRetryFromTheSameUserMessage", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(events([{ $type: "error", message: "The model is busy." }]))
      .mockReturnValueOnce(events([{ $type: "content", content: "Hello" }, { $type: "done" }]));
    const { result } = renderController();
    await act(() => result.current.addUserMessage("Hi"));
    const failedWith = result.current.generationError;

    // Act
    await act(() => result.current.retryGeneration());

    // Assert
    expect(failedWith).toBe("The model is busy.");
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
    expect(result.current.generationError).toBeNull();
  });

  it("WhenAReplyFailsPartWayThrough_ShouldRetryInPlaceOfThePartialReply", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(
        events([
          { $type: "content", content: "Hel" },
          { $type: "error", message: "The model is busy." },
        ]),
      )
      .mockReturnValueOnce(events([{ $type: "content", content: "Hello" }, { $type: "done" }]));
    const { result } = renderController();
    await act(() => result.current.addUserMessage("Hi"));

    // Act
    await act(() => result.current.retryGeneration());

    // Assert
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
  });

  it("WhenTheConnectionWasLost_ShouldPickTheRunUpInsteadOfStartingAnother", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([], new TypeError("network error")),
    );
    vi.mocked(hermesApi.getConversation)
      .mockRejectedValueOnce(new TypeError("network error"))
      .mockResolvedValueOnce(
        saved({
          messages: [message(Role.User, "Hi", 0), message(Role.Assistant, "Hello", 1)],
        }),
      );
    const { result } = renderController({ conversationId: "c1" });
    await act(() => result.current.addUserMessage("Hi"));
    const failedWith = result.current.generationError;

    // Act
    await act(() => result.current.retryGeneration());

    // Assert
    expect(failedWith).toContain("connection was lost");
    expect(streamCompletion).toHaveBeenCalledTimes(1);
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
    expect(result.current.generationError).toBeNull();
  });

  it("WhenAUserMessageIsRetried_ShouldKeepItAndAskForItsReply", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(events([{ $type: "done" }]))
      .mockReturnValueOnce(events([{ $type: "content", content: "Hello" }, { $type: "done" }]));
    const { result } = renderController();
    await act(() => result.current.addUserMessage("Hi"));

    // Act
    await act(() => result.current.retryMessage(0));

    // Assert
    expect(shown(result)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
  });
});

describe("toChatMessage", () => {
  it("ShouldGiveEachMessageItsOwnClientId", () => {
    // Arrange
    const message = { role: Role.User, content: "Hi" };

    // Act
    const first = toChatMessage(message);
    const second = toChatMessage(message);

    // Assert
    expect(first).toMatchObject(message);
    expect(first.clientId).toBeTruthy();
    expect(first.clientId).not.toBe(second.clientId);
  });
});

describe("toMessageInput", () => {
  it("ShouldDropTheClientIdBeforeTheMessageIsSent", () => {
    // Arrange
    const message = { clientId: "client-1", role: Role.Assistant, content: "Hello", sortOrder: 2 };

    // Act
    const input = toMessageInput(message);

    // Assert
    expect(input).toEqual({ role: Role.Assistant, content: "Hello", sortOrder: 2 });
  });
});
