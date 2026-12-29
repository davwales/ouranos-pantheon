import { EMPTY_TREE, type MessageTree } from "@/app/(hermes)/_components/message-tree";
import { toMessageTree, useMessageController } from "@/app/(hermes)/_hooks/use-message-controller";
import { ApiError } from "@/lib/api-client";
import { hermesApi, streamCompact, streamCompletion, streamRun } from "@/app/(hermes)/_api/hermes";
import {
  type CompactChunk,
  type CompletionChunk,
  Role,
  type SavedConversation,
} from "@/app/(hermes)/_api/hermes-types";
import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/app/(hermes)/_api/hermes", () => ({
  hermesApi: {
    getConversation: vi.fn(),
    stopRun: vi.fn(),
    updateMessage: vi.fn(),
    deleteMessage: vi.fn(),
  },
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

// Each message follows the one before it, as in a conversation without branches.
function message(role: Role, content: string, sortOrder: number) {
  return {
    id: `m${sortOrder}`,
    parentId: sortOrder === 0 ? null : `m${sortOrder - 1}`,
    role,
    content,
    sortOrder,
    parts: [],
  };
}

function saved(update: Partial<SavedConversation>): SavedConversation {
  return {
    messages: [],
    activeMessageId: null,
    tokenUsage: null,
    hasActiveRun: false,
    ...update,
  } as SavedConversation;
}

/** The question of the last turn, saved as the server does: under the id it was sent with. */
function sentQuestion() {
  const turn = vi.mocked(streamCompletion).mock.lastCall?.[0].turn;
  return { ...message(Role.User, "Hi", 0), id: turn?.messageId ?? "" };
}

function answeredQuestion() {
  const question = sentQuestion();
  return [question, { ...message(Role.Assistant, "Hello", 1), parentId: question.id }];
}

/** A question with two replies, the second one shown. */
function twoReplies(): MessageTree {
  return {
    all: [
      message(Role.User, "Hi", 0),
      message(Role.Assistant, "First", 1),
      { ...message(Role.Assistant, "Second", 2), parentId: "m0" },
    ],
    leafId: "m2",
  };
}

function reply(content: string): AsyncGenerator<CompletionChunk> {
  return events([{ $type: "content", content }, { $type: "done" }]);
}

async function* compaction(...chunks: CompactChunk[]): AsyncGenerator<CompactChunk> {
  yield* chunks;
}

function compactedTo(content: string): AsyncGenerator<CompactChunk> {
  return compaction(
    { $type: "content", content },
    { $type: "complete", summaryMessageId: null },
  );
}

/** Streams the start of a summary, then waits like a slow model until it is aborted. */
async function* compactionUntilAborted(signal?: AbortSignal): AsyncGenerator<CompactChunk> {
  yield { $type: "content", content: "They" };
  await new Promise((_, reject) => {
    signal?.addEventListener("abort", () => reject(signal.reason));
  });
}

function greeting(): MessageTree {
  return {
    all: [message(Role.User, "Hi", 0), message(Role.Assistant, "Hello", 1)],
    leafId: "m1",
  };
}

function greetingWithSummary(): MessageTree {
  return {
    all: [
      ...greeting().all,
      message(Role.Summary, "Old summary", 2),
      message(Role.User, "And then?", 3),
    ],
    leafId: "m3",
  };
}

function renderController(
  params: {
    conversationId?: string;
    hasActiveRun?: boolean;
    initialMessages?: MessageTree;
    onShownBranchChange?: (activeMessageId: string | null) => void;
  } = {},
) {
  return renderHook(() =>
    useMessageController({
      initialMessages: EMPTY_TREE,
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
    const [user, assistant] = result.current.messages;
    expect(streamCompletion).toHaveBeenCalledWith(
      expect.objectContaining({
        conversationId: "c1",
        turn: { messageId: user.id, parentId: null, replyId: assistant.id },
      }),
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
    vi.mocked(hermesApi.getConversation)
      .mockResolvedValueOnce(
        saved({ messages: [message(Role.User, "Hi", 0)], activeMessageId: "m0", hasActiveRun: true }),
      )
      .mockResolvedValueOnce(
        saved({
          messages: [message(Role.User, "Hi", 0), message(Role.Assistant, "Hello", 1)],
          activeMessageId: "m1",
        }),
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
    await waitFor(() => expect(result.current.messages[1].id).toBe("m1"));
    expect(result.current.isGenerating).toBe(false);
  });

  it("WhenTheConnectionDropsMidReply_ShouldPickTheRunUpAgain", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([{ $type: "content", content: "Hel" }], new TypeError("network error")),
    );
    vi.mocked(hermesApi.getConversation)
      .mockImplementationOnce(async () => {
        const question = sentQuestion();
        return saved({ messages: [question], activeMessageId: question.id, hasActiveRun: true });
      })
      .mockImplementationOnce(async () =>
        saved({ messages: answeredQuestion(), activeMessageId: "m1" }),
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
    vi.mocked(hermesApi.getConversation).mockImplementation(async () =>
      saved({ messages: answeredQuestion() }),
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

  it("WhenAMessageNeverReachedTheServer_ShouldKeepItAndSendItAgainOnRetry", async () => {
    // Arrange
    const earlier = [message(Role.User, "Hey", 0), message(Role.Assistant, "Yes?", 1)];
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(events([], new TypeError("Failed to fetch")))
      .mockReturnValueOnce(reply("Hello"));
    vi.mocked(hermesApi.getConversation).mockResolvedValue(
      saved({ messages: earlier, activeMessageId: "m1" }),
    );
    const { result } = renderController({
      conversationId: "c1",
      initialMessages: { all: earlier, leafId: "m1" },
    });

    // Act
    await act(() => result.current.addUserMessage("Hi"));
    const failedWith = result.current.generationError;
    const shownAfterFailure = shown(result);
    await act(() => result.current.retryGeneration());

    // Assert
    expect(failedWith).toContain("could not be sent");
    expect(shownAfterFailure.at(-1)).toEqual({ role: Role.User, content: "Hi" });
    expect(shown(result).slice(-2)).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Hello" },
    ]);
    expect(result.current.generationError).toBeNull();
  });

  it("WhenTheServerComesBackWithoutTheMessage_ShouldKeepItForAnotherRetry", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(events([], new TypeError("Failed to fetch")));
    vi.mocked(hermesApi.getConversation)
      .mockRejectedValueOnce(new TypeError("Failed to fetch"))
      .mockResolvedValueOnce(saved({}));
    const { result } = renderController({ conversationId: "c1" });
    await act(() => result.current.addUserMessage("Hi"));

    // Act
    await act(() => result.current.retryGeneration());

    // Assert
    expect(shown(result)).toEqual([{ role: Role.User, content: "Hi" }]);
    expect(result.current.generationError).toContain("could not be sent");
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

  it("WhenAReplyFailsPartWayThrough_ShouldRetryOnABranchBesideThePartialReply", async () => {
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
    expect(result.current.allMessages.map((m) => m.content)).toEqual(["Hi", "Hel", "Hello"]);
  });

  it("WhenTheConnectionWasLost_ShouldPickTheRunUpInsteadOfStartingAnother", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(
      events([], new TypeError("network error")),
    );
    vi.mocked(hermesApi.getConversation)
      .mockRejectedValueOnce(new TypeError("network error"))
      .mockImplementationOnce(async () => saved({ messages: answeredQuestion() }));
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

  it("WhenAReplyIsRetried_ShouldKeepTheOriginalOnABranchThatCanBeShownAgain", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(reply("First"))
      .mockReturnValueOnce(reply("More"))
      .mockReturnValueOnce(reply("Second"));
    const onShownBranchChange = vi.fn();
    const { result } = renderController({ conversationId: "c1", onShownBranchChange });
    await act(() => result.current.addUserMessage("Hi"));
    await act(() => result.current.addUserMessage("Go on"));
    const original = result.current.messages[1];

    // Act
    await act(() => result.current.retryMessage(1));
    const retried = shown(result);
    act(() => result.current.showBranch(original.id));

    // Assert
    expect(retried).toEqual([
      { role: Role.User, content: "Hi" },
      { role: Role.Assistant, content: "Second" },
    ]);
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "First", "Go on", "More"]);
    expect(onShownBranchChange).toHaveBeenCalledExactlyOnceWith(result.current.messages[3].id);
  });

  it("WhenAUserMessageIsEdited_ShouldAnswerItOnANewBranch", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(reply("Hello"))
      .mockReturnValueOnce(reply("Good day"));
    const { result } = renderController({ conversationId: "c1" });
    await act(() => result.current.addUserMessage("Hi"));
    const original = result.current.messages[0];

    // Act
    await act(() => result.current.editMessage(original.id, "Greetings"));

    // Assert
    const [edited, answer] = result.current.messages;
    expect(shown(result).map((m) => m.content)).toEqual(["Greetings", "Good day"]);
    expect(edited.id).not.toBe(original.id);
    expect(result.current.allMessages).toContainEqual(original);
    expect(streamCompletion).toHaveBeenLastCalledWith(
      expect.objectContaining({
        turn: { messageId: edited.id, parentId: null, replyId: answer.id },
      }),
      expect.any(AbortSignal),
    );
  });

  it("WhenAReplyIsEdited_ShouldChangeItWhereItStandsAndSaveOnlyThatMessage", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(reply("Helo"));
    const { result } = renderController({ conversationId: "c1" });
    await act(() => result.current.addUserMessage("Hi"));
    const { id } = result.current.messages[1];

    // Act
    const isSaved = await act(() => result.current.editMessage(id, "Hello"));

    // Assert
    expect(isSaved).toBe(true);
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Hello"]);
    expect(result.current.allMessages).toHaveLength(2);
    expect(hermesApi.updateMessage).toHaveBeenCalledExactlyOnceWith("c1", id, {
      content: "Hello",
      parts: [{ $type: "text", content: "Hello" }],
    });
  });

  it("WhenTheBranchIsSwitchedWhileEditing_ShouldChangeTheReplyThatWasOpened", async () => {
    // Arrange
    const { result } = renderController({ initialMessages: twoReplies() });
    act(() => result.current.showBranch("m1"));

    // Act
    await act(() => result.current.editMessage("m2", "Second, corrected"));

    // Assert
    expect(result.current.allMessages.map((m) => m.content)).toEqual([
      "Hi",
      "First",
      "Second, corrected",
    ]);
  });

  it("WhenAnEditCannotBeSaved_ShouldUndoItAndSaySo", async () => {
    // Arrange
    vi.mocked(hermesApi.updateMessage).mockRejectedValueOnce(new TypeError("Failed to fetch"));
    const { result } = renderController({ conversationId: "c1", initialMessages: twoReplies() });

    // Act
    const isSaved = await act(() => result.current.editMessage("m2", "Corrected"));

    // Assert
    expect(isSaved).toBe(false);
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Second"]);
    expect(result.current.saveError).toBe("Your change could not be saved. Please try again.");
  });

  it("WhenAMessageIsDeleted_ShouldDeleteItsBranchAndShowTheOneBesideIt", async () => {
    // Arrange
    const { all, leafId } = twoReplies();
    const followUp = { ...message(Role.User, "More", 3), parentId: leafId };
    const { result } = renderController({
      conversationId: "c1",
      initialMessages: { all: [...all, followUp], leafId: followUp.id },
    });

    // Act
    await act(async () => result.current.deleteMessage(1));

    // Assert
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "First"]);
    expect(result.current.allMessages).toHaveLength(2);
    expect(hermesApi.deleteMessage).toHaveBeenCalledExactlyOnceWith("c1", "m2", "m3");
  });

  it("WhenTheConversationContinuedSomewhereElse_ShouldShowItsLatestMessagesInsteadOfDeleting", async () => {
    // Arrange
    const { all, leafId } = twoReplies();
    const unseen = { ...message(Role.User, "From another tab", 3), parentId: leafId };
    vi.mocked(hermesApi.deleteMessage).mockRejectedValueOnce(new ApiError(409, "Conflict"));
    vi.mocked(hermesApi.getConversation).mockResolvedValueOnce(
      saved({ messages: [...all, unseen] as SavedConversation["messages"], activeMessageId: "m3" }),
    );
    const { result } = renderController({ conversationId: "c1", initialMessages: twoReplies() });

    // Act
    await act(async () => result.current.deleteMessage(1));

    // Assert
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Second", "From another tab"]);
    expect(result.current.saveError).toContain("changed somewhere else");
  });

  it("WhenARetriedReplySaysNothing_ShouldGoBackToTheReplyItHad", async () => {
    // Arrange
    vi.mocked(streamCompletion)
      .mockReturnValueOnce(reply("First"))
      .mockReturnValueOnce(events([{ $type: "error", message: "The model is busy." }]));
    const { result } = renderController();
    await act(() => result.current.addUserMessage("Hi"));

    // Act
    await act(() => result.current.retryMessage(1));

    // Assert
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "First"]);
    expect(result.current.generationError).toBe("The model is busy.");
  });

  it("WhenASavedConversationIsCompacted_ShouldSayWhereTheSummaryIsSaved", async () => {
    // Arrange
    vi.mocked(streamCompletion).mockReturnValueOnce(reply("Hello"));
    vi.mocked(streamCompact).mockReturnValueOnce(compactedTo("They greeted."));
    const { result } = renderController({ conversationId: "c1" });
    await act(() => result.current.addUserMessage("Hi"));
    const last = result.current.messages[1];

    // Act
    await act(() => result.current.compactMessages());

    // Assert
    const added = result.current.messages[2];
    expect(added).toMatchObject({ role: Role.Summary, content: "They greeted.", parentId: last.id });
    expect(streamCompact).toHaveBeenCalledWith(
      expect.objectContaining({ summaryMessageId: added.id, parentMessageId: last.id }),
      expect.any(AbortSignal),
    );
  });

  it("WhenTheFirstCompactionFails_ShouldSaySoUntilARetrySucceeds", async () => {
    // Arrange
    vi.mocked(streamCompact)
      .mockReturnValueOnce(compaction({ $type: "error", message: "Compaction failed." }))
      .mockReturnValueOnce(compactedTo("They greeted."));
    const { result } = renderController({ initialMessages: greeting() });

    // Act
    await act(() => result.current.compactMessages());
    const failedWith = result.current.compactionError;
    const shownAfterFailure = shown(result).map((m) => m.content);
    await act(() => result.current.retryCompaction());

    // Assert
    expect(failedWith).toBe("Compaction failed.");
    expect(shownAfterFailure).toEqual(["Hi", "Hello"]);
    expect(result.current.compactionError).toBeNull();
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Hello", "They greeted."]);
  });

  it("WhenACompactionAfterASummaryFails_ShouldRetryItWithTheMessagesAfterThatSummary", async () => {
    // Arrange
    vi.mocked(streamCompact)
      .mockReturnValueOnce(compaction({ $type: "error", message: "Compaction failed." }))
      .mockReturnValueOnce(compactedTo("They talked more."));
    const { result } = renderController({ initialMessages: greetingWithSummary() });

    // Act
    await act(() => result.current.compactMessages());
    await act(() => result.current.retryCompaction());

    // Assert
    expect(vi.mocked(streamCompact).mock.calls[1][0].messages.map((m) => m.content)).toEqual([
      "Hi",
      "Hello",
      "Old summary",
      "And then?",
    ]);
    expect(shown(result).map((m) => m.content)).toEqual([
      "Hi",
      "Hello",
      "Old summary",
      "And then?",
      "They talked more.",
    ]);
  });

  it("WhenReplacingASummaryFails_ShouldShowTheOldOneAndRetryFromWhereItStarted", async () => {
    // Arrange
    vi.mocked(streamCompact)
      .mockReturnValueOnce(compaction({ $type: "error", message: "Compaction failed." }))
      .mockReturnValueOnce(compactedTo("New summary"));
    const { result } = renderController({ initialMessages: greetingWithSummary() });

    // Act
    await act(() => result.current.retryMessage(2));
    const shownAfterFailure = shown(result).map((m) => m.content);
    await act(() => result.current.retryCompaction());

    // Assert
    expect(shownAfterFailure).toEqual(["Hi", "Hello", "Old summary", "And then?"]);
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Hello", "New summary"]);
  });

  it("WhenTheChatGoesOnAfterAFailedCompaction_ShouldDropTheError", async () => {
    // Arrange
    vi.mocked(streamCompact).mockReturnValueOnce(
      compaction({ $type: "error", message: "Compaction failed." }),
    );
    vi.mocked(streamCompletion).mockReturnValueOnce(reply("Fine"));
    const { result } = renderController({ initialMessages: greeting() });
    await act(() => result.current.compactMessages());

    // Act
    await act(() => result.current.addUserMessage("How are you?"));

    // Assert
    expect(result.current.compactionError).toBeNull();
  });

  it("WhenACompactionIsStopped_ShouldAbortItAndShowNoError", async () => {
    // Arrange
    vi.mocked(streamCompact).mockImplementationOnce((_, signal) => compactionUntilAborted(signal));
    const { result } = renderController({
      conversationId: "c1",
      initialMessages: greeting(),
    });
    act(() => void result.current.compactMessages());
    await waitFor(() => expect(shown(result).at(-1)?.content).toBe("They"));

    // Act
    act(() => result.current.stop());

    // Assert
    await waitFor(() => expect(result.current.isGenerating).toBe(false));
    expect(result.current.isCompacting).toBe(false);
    expect(result.current.compactionError).toBeNull();
    expect(shown(result).map((m) => m.content)).toEqual(["Hi", "Hello"]);
    expect(hermesApi.stopRun).not.toHaveBeenCalled();
  });

  it("WhenThePageIsLeftDuringACompaction_ShouldLetItFinish", async () => {
    // Arrange
    vi.mocked(streamCompact).mockImplementationOnce((_, signal) => compactionUntilAborted(signal));
    const { result, unmount } = renderController({ initialMessages: greeting() });
    act(() => void result.current.compactMessages());
    await waitFor(() => expect(shown(result).at(-1)?.content).toBe("They"));

    // Act
    unmount();

    // Assert
    expect(vi.mocked(streamCompact).mock.lastCall?.[1]?.aborted).toBe(false);
  });
});

describe("toMessageTree", () => {
  const messages = [
    message(Role.User, "Hi", 0),
    message(Role.Assistant, "First", 1),
    { ...message(Role.Assistant, "Second", 2), parentId: "m0" },
  ];

  it("ShouldShowTheActiveMessagesBranchToItsEnd", () => {
    // Act
    const tree = toMessageTree(saved({ messages, activeMessageId: "m0" }));

    // Assert
    expect(tree).toEqual({ all: messages, leafId: "m2" });
  });

  it("WhenAReplyIsBeingGenerated_ShouldEndAtTheMessageBeingAnswered", () => {
    // Act
    const tree = toMessageTree(saved({ messages, activeMessageId: "m0", hasActiveRun: true }));

    // Assert
    expect(tree.leafId).toBe("m0");
  });

  it("WhenNoMessageIsActive_ShouldShowTheNewestBranch", () => {
    // Act
    const tree = toMessageTree(saved({ messages }));

    // Assert
    expect(tree.leafId).toBe("m2");
  });
});
