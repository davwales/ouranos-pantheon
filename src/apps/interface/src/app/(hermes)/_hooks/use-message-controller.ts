"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useStreamingMessage } from "@/app/(hermes)/_hooks/use-streaming-message";
import { ApiError } from "@/lib/api-client";
import { hermesApi, streamCompletion, streamCompact, streamRun } from "@/app/(hermes)/_api/hermes";
import {
  type CompletionChunk,
  type ImageMessagePart,
  type MessageInput,
  type ReasoningEffort,
  Role,
  type SavedConversation,
} from "@/app/(hermes)/_api/hermes-types";
import { type LoraFormInput, TraitFormInput } from "@/app/(hermes)/_lib/types";
import {
  type AssistantChatPart,
  applyEvent,
  finishParts,
  textOf,
} from "@/components/shared/ai-assistant/assistant-chat-parts";
import {
  imagesOf,
  toMessageParts,
  toolCallsOf,
  withEditedText,
} from "@/app/(hermes)/_components/message-parts";
import {
  type MessageTree,
  append,
  branchOf,
  latestLeafOf,
  prune,
  splice,
  update,
} from "@/app/(hermes)/_components/message-tree";
import { generateID } from "@/lib/utils";

const FALLBACK_ERROR = "The response could not be generated. Please try again.";
const LOST_ERROR =
  "The connection was lost. Retry or reload the page to pick the reply up again.";
const UNSENT_ERROR = "Your message could not be sent. Retry to send it again.";
const UNSAVED_ERROR = "Your change could not be saved. Please try again.";
const OUTDATED_ERROR =
  "This conversation was changed somewhere else, so your change was not saved. You now see the latest messages.";

/**
 * The messages of a saved conversation and the branch to show. While a reply is being generated
 * the active message is the one being answered, so the reply goes right under it; otherwise the
 * branch it is on is shown to its end.
 */
export function toMessageTree(
  saved: Pick<SavedConversation, "messages" | "activeMessageId" | "hasActiveRun">,
): MessageTree {
  return {
    all: saved.messages,
    leafId: saved.hasActiveRun
      ? saved.activeMessageId
      : latestLeafOf(saved.messages, saved.activeMessageId),
  };
}

export type TokenUsage = {
  inputTokens: number;
  outputTokens: number;
  totalTokens: number;
};

export function useMessageController(params: {
  initialMessages: MessageTree;
  initialTokenUsage: TokenUsage | null;
  model: {
    modelIdentifier: string;
    systemPrompt: string;
    temperature?: number | null;
    maxTokens?: number | null;
  };
  reasoningEffort: ReasoningEffort | null;
  toolSetId: string | null;
  persona: {
    name: string;
    description: string;
    personality?: string | null;
    scenario?: string | null;
  };
  activeTraits: TraitFormInput[];
  activeLoras: LoraFormInput[];
  conversationId?: string;
  /** A reply was being generated when the saved conversation loaded, so the chat follows it. */
  hasActiveRun?: boolean;
  onTokenUsageChange?: (usage: TokenUsage | null) => void;
  onSystemPromptChange?: (prompt: string | null) => void;
  onShownBranchChange?: (activeMessageId: string | null) => void;
}): {
  /** The shown branch. */
  messages: MessageInput[];
  /** The messages on every branch. */
  allMessages: MessageInput[];
  streamingParts: AssistantChatPart[] | null;
  isGenerating: boolean;
  generationError: string | null;
  /** Why the last edit or deletion was not saved. */
  saveError: string | null;
  stop: () => void;
  isCompacting: boolean;
  compactionError: string | null;
  tokenUsage: TokenUsage | null;
  addUserMessage: (content: string, image?: ImageMessagePart) => Promise<void>;
  /** Resolves to false when the edit was not saved. */
  editMessage: (messageId: string, content: string) => Promise<boolean>;
  deleteMessage: (index: number) => void;
  retryMessage: (index: number) => Promise<void>;
  retryGeneration: () => Promise<void>;
  compactMessages: () => Promise<void>;
  retryCompaction: () => Promise<void>;
  showBranch: (messageId: string) => void;
} {
  const {
    initialMessages,
    initialTokenUsage,
    model,
    reasoningEffort,
    toolSetId,
    persona,
    activeTraits,
    activeLoras,
    conversationId,
    hasActiveRun = false,
    onTokenUsageChange,
    onSystemPromptChange,
    onShownBranchChange,
  } = params;

  const [tree, setTree] = useState(initialMessages);
  const messages = useMemo(() => branchOf(tree), [tree]);
  const [isCompacting, setIsCompacting] = useState(false);
  /** The compaction that failed, and the message it summarized up to. */
  const [failedCompaction, setFailedCompaction] = useState<{
    error: string;
    leafId: string | null;
  } | null>(null);
  const [tokenUsage, setTokenUsage] = useState<TokenUsage | null>(
    initialTokenUsage,
  );

  const [streamingParts, setStreamingParts] = useState<AssistantChatPart[] | null>(null);
  const [generationError, setGenerationError] = useState<string | null>(null);
  const [saveError, setSaveError] = useState<string | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  /** Not aborted when the page is left, so the server still saves the summary. */
  const compactionAbortRef = useRef<AbortController | null>(null);
  const isResumingRef = useRef(false);
  /** What the last turn was sent with, to put back when it never reached the server. */
  const attemptedRef = useRef<MessageTree | null>(null);

  const { isStreaming: isCompactionStreaming, startStream } = useStreamingMessage();
  const isGenerating = streamingParts !== null || isCompactionStreaming;

  useEffect(() => () => abortRef.current?.abort(), []);

  const getMessagesForLlm = useCallback(
    (allMessages: MessageInput[]): MessageInput[] => {
      const lastSummaryIndex = allMessages.findLastIndex(
        (m) => m.role === Role.Summary,
      );

      if (lastSummaryIndex === -1) {
        return allMessages;
      }

      const messagesAfterSummary = allMessages.slice(lastSummaryIndex);
      return messagesAfterSummary.map((m) =>
        m.role === Role.Summary ? { ...m, role: Role.Assistant } : m,
      );
    },
    [],
  );

  // Shows one reply as it streams and keeps it once the stream ends. Returns what broke the
  // stream, if anything did.
  const followReply = useCallback(
    async (
      replyId: string,
      open: (signal: AbortSignal) => AsyncGenerator<CompletionChunk>,
    ): Promise<unknown> => {
      const controller = new AbortController();
      abortRef.current = controller;
      setGenerationError(null);
      setFailedCompaction(null);
      setSaveError(null);
      setStreamingParts([]);
      setTree((prev) => append(prev, { id: replyId, role: Role.Assistant, content: "" }));

      let parts: AssistantChatPart[] = [];
      let failure: string | null = null;
      let broken: unknown = null;
      try {
        for await (const event of open(controller.signal)) {
          switch (event.$type) {
            case "instructions":
              onSystemPromptChange?.(event.instructions);
              break;
            case "usage": {
              const usage = {
                inputTokens: event.inputTokens,
                outputTokens: event.outputTokens,
                totalTokens: event.contextTokens,
              };
              setTokenUsage(usage);
              onTokenUsageChange?.(usage);
              break;
            }
            case "error":
              failure = event.message;
              break;
            case "done":
            case "action":
              break;
            default:
              parts = applyEvent(parts, event, Date.now(), generateID());
              setStreamingParts(parts);
          }
        }
      } catch (error) {
        if (!controller.signal.aborted) {
          broken = error;
          failure = error instanceof Error && error.message ? error.message : FALLBACK_ERROR;
        }
      }

      if (abortRef.current === controller) {
        abortRef.current = null;
      }

      // A reply with neither text nor an image is dropped so the user can retry from their own
      // message.
      const finished = finishParts(parts, Date.now());
      const content = textOf(finished);
      const isAnswered = content !== "" || finished.some((part) => part.kind === "image");

      setTree((prev) =>
        isAnswered
          ? update(prev, replyId, { content, parts: toMessageParts(finished) })
          : prune(prev, replyId),
      );

      setGenerationError(failure);
      setStreamingParts(null);
      return broken;
    },
    [onTokenUsageChange, onSystemPromptChange],
  );

  // A saved conversation's turn runs on the server whether or not anyone is watching. After a
  // reload or a lost connection the saved messages are the truth again, and a turn that is
  // still running is followed from its start. The followed reply's id is the server's to know,
  // so the saved messages are loaded once more when the turn ends. A turn the server never got
  // is only known here, so its message is kept for the user to send again.
  const resume = useCallback(async () => {
    if (!conversationId || isResumingRef.current) return;

    isResumingRef.current = true;
    try {
      while (true) {
        const saved = await hermesApi.getConversation(conversationId);
        const attempted = attemptedRef.current;
        const isUnsent =
          attempted !== null &&
          !saved.hasActiveRun &&
          !saved.messages.some((m) => m.id === attempted.leafId);

        setTree(isUnsent ? attempted : toMessageTree(saved));
        setTokenUsage(saved.tokenUsage ?? null);
        setGenerationError(isUnsent ? UNSENT_ERROR : null);

        if (!saved.hasActiveRun) return;

        await followReply(generateID(), (signal) => streamRun(conversationId, signal));
      }
    } catch {
      setGenerationError(LOST_ERROR);
    } finally {
      isResumingRef.current = false;
    }
  }, [conversationId, followReply]);

  const resumeRef = useRef(resume);
  useEffect(() => {
    resumeRef.current = resume;
  });

  useEffect(() => {
    if (hasActiveRun) void resumeRef.current();
  }, [hasActiveRun]);

  // Asks for a reply to the last message of the given tree's shown branch.
  const generateCompletion = useCallback(
    async (current: MessageTree) => {
      const currentMessages = branchOf(current);
      const last = currentMessages.at(-1);
      if (isGenerating || !last) return;

      attemptedRef.current = current;
      const replyId = generateID();
      const broken = await followReply(replyId, (signal) =>
        streamCompletion(
          {
            conversation: {
              model: {
                modelIdentifier: model.modelIdentifier,
                systemPrompt: model.systemPrompt,
                temperature: model.temperature,
                maxTokens: model.maxTokens,
              },
              persona: {
                name: persona.name,
                description: persona.description,
                personality: persona.personality,
                scenario: persona.scenario,
              },
              traits: activeTraits.map((t) => ({
                name: t.name,
                content: t.content,
              })),
              messages: getMessagesForLlm(currentMessages).map(
                ({ role, content, parts: messageParts }) => ({
                  role,
                  content,
                  toolCalls: toolCallsOf(messageParts),
                  images: role === Role.User ? imagesOf(messageParts) : undefined,
                }),
              ),
              reasoningEffort,
              loraIds: activeLoras.flatMap((l) => (l.id ? [l.id] : [])),
              toolSetId,
            },
            ...(conversationId
              ? {
                  conversationId,
                  turn: { messageId: last.id, parentId: last.parentId, replyId },
                }
              : {}),
          },
          signal,
        ),
      );

      // The server answered with an error when it is an ApiError; anything else is the
      // connection, and the turn may be running or may never have arrived.
      if (broken && !(broken instanceof ApiError)) {
        await resume();
      }
    },
    [
      isGenerating,
      followReply,
      resume,
      getMessagesForLlm,
      model,
      reasoningEffort,
      toolSetId,
      persona,
      activeTraits,
      activeLoras,
      conversationId,
    ],
  );

  // A saved conversation's turn is stopped on the server, which ends the stream; aborting would
  // only stop watching it.
  const stop = useCallback(() => {
    if (compactionAbortRef.current) {
      compactionAbortRef.current.abort();
    } else if (conversationId) {
      hermesApi.stopRun(conversationId).catch(() => abortRef.current?.abort());
    } else {
      abortRef.current?.abort();
    }
  }, [conversationId]);

  const addUserMessage = useCallback(
    async (content: string, image?: ImageMessagePart) => {
      if (!content.trim() || isCompacting || isGenerating) return;

      const next = append(tree, {
        id: generateID(),
        role: Role.User,
        content,
        ...(image ? { parts: [image] } : {}),
      });
      setTree(next);
      await generateCompletion(next);
    },
    [tree, isCompacting, isGenerating, generateCompletion],
  );

  // A change is shown at once and undone when it can't be saved. When the conversation changed
  // somewhere else, its saved messages are shown instead, so the user can decide again.
  const save = useCallback(
    async (next: MessageTree, request: (conversationId: string) => Promise<unknown>) => {
      setSaveError(null);
      setFailedCompaction(null);
      setTree(next);
      if (!conversationId) return true;

      try {
        await request(conversationId);
        return true;
      } catch (error) {
        const isOutdated =
          error instanceof ApiError && (error.status === 404 || error.status === 409);
        if (isOutdated) {
          attemptedRef.current = null;
          await resume();
        } else {
          setTree(tree);
        }
        setSaveError(isOutdated ? OUTDATED_ERROR : UNSAVED_ERROR);
        return false;
      }
    },
    [tree, conversationId, resume],
  );

  // An edited user message is a new question: it starts a branch beside the original and is
  // answered there, so the original and what followed it stay. Any other message is a reply
  // being corrected, which changes where it stands.
  const editMessage = useCallback(
    async (messageId: string, content: string) => {
      const message = tree.all.find((m) => m.id === messageId);
      if (!message) return false;

      if (message.role === Role.User) {
        const next = append(
          { ...tree, leafId: message.parentId },
          { ...message, id: generateID(), content },
        );
        setTree(next);
        await generateCompletion(next);
        return true;
      }

      const change = { content, parts: withEditedText(message.parts, content) };
      return save(update(tree, messageId, change), (id) =>
        hermesApi.updateMessage(id, messageId, change),
      );
    },
    [tree, generateCompletion, save],
  );

  // Deleting a message deletes its branch: the message and what follows it. A summary alone is
  // lifted out, which brings back the messages it stood for.
  const deleteMessage = useCallback(
    (index: number) => {
      const { id, role } = messages[index];
      const next = role === Role.Summary ? splice(tree, id) : prune(tree, id);
      const kept = new Set(next.all.map((m) => m.id));
      const lastDeletedId = tree.all.findLast((m) => !kept.has(m.id))?.id ?? id;
      void save(next, (savedId) => hermesApi.deleteMessage(savedId, id, lastDeletedId));
    },
    [tree, messages, save],
  );

  const showBranch = useCallback(
    (messageId: string) => {
      if (isGenerating || isCompacting) return;

      const leafId = latestLeafOf(tree.all, messageId);
      setTree({ ...tree, leafId });
      setFailedCompaction(null);
      onShownBranchChange?.(leafId);
    },
    [tree, isGenerating, isCompacting, onShownBranchChange],
  );

  // Summarizes the given tree's shown branch into a summary at its end.
  const compact = useCallback(async (current: MessageTree) => {
    if (isCompacting || isGenerating) return;

    const messagesToCompact = branchOf(current);
    if (!messagesToCompact.some((m) => m.role === Role.User || m.role === Role.Assistant)) return;

    const controller = new AbortController();
    compactionAbortRef.current = controller;
    setIsCompacting(true);
    setFailedCompaction(null);

    const summaryId = generateID();
    let summary = "";
    setTree(append(current, { id: summaryId, role: Role.Summary, content: "" }));

    const endCompaction = () => {
      compactionAbortRef.current = null;
      setIsCompacting(false);
    };

    const failCompaction = (error: string) => {
      setTree((prev) => prune(prev, summaryId));
      setFailedCompaction({ error, leafId: current.leafId });
      endCompaction();
    };

    await startStream({
      generator: () =>
        streamCompact(
          {
            ...(conversationId
              ? { conversationId, summaryMessageId: summaryId, parentMessageId: current.leafId }
              : {}),
            modelIdentifier: model.modelIdentifier,
            personaName: persona.name,
            personaDescription: persona.description,
            messages: messagesToCompact,
          },
          controller.signal,
        ),
      chunkHandlers: {
        onContent: (content) => {
          summary += content;
          setTree((prev) => update(prev, summaryId, { content: summary }));
        },
        onUsage: (usage) => {
          const compactUsage = {
            inputTokens: 0,
            outputTokens: usage.outputTokens,
            totalTokens: usage.outputTokens,
          };
          setTokenUsage(compactUsage);
          onTokenUsageChange?.(compactUsage);
        },
        onComplete: endCompaction,
        onErrorMessage: (message) => {
          failCompaction(message);
        },
      },
      onError: (error) => {
        if (controller.signal.aborted) {
          setTree((prev) => prune(prev, summaryId));
          endCompaction();
          return;
        }

        console.error("Error compacting conversation:", error);
        failCompaction("Compaction failed. Please try again.");
      },
    });
  }, [
    isCompacting,
    isGenerating,
    startStream,
    model,
    persona,
    conversationId,
    onTokenUsageChange,
  ]);

  const compactMessages = useCallback(() => compact(tree), [compact, tree]);

  // A summary that could not be replaced is shown again, so the retry goes back to where the
  // failed compaction started.
  const retryCompaction = useCallback(async () => {
    if (failedCompaction) {
      await compact({ ...tree, leafId: failedCompaction.leafId });
    }
  }, [compact, tree, failedCompaction]);

  // Retrying a reply or a summary starts a branch beside it: the original, and whatever followed
  // it, can be returned to. Retrying a user message asks for the reply it never got.
  const retryMessage = useCallback(
    async (index: number) => {
      const message = messages[index];
      const next = message.role === Role.User ? tree : { ...tree, leafId: message.parentId };
      setTree(next);

      if (message.role === Role.Summary) {
        await compact(next);
        return;
      }

      await generateCompletion(next);
    },
    [tree, messages, compact, generateCompletion],
  );

  // Retries the turn that failed without the user having to send anything new. After a lost
  // connection the turn may still be running on the server, so it is picked up, not started again.
  const retryGeneration = useCallback(async () => {
    if (isGenerating || isCompacting) return;

    if (generationError === LOST_ERROR) {
      await resume();
      return;
    }

    const last = messages.at(-1);
    if (last?.role === Role.User || last?.role === Role.Assistant) {
      await retryMessage(messages.length - 1);
    }
  }, [isGenerating, isCompacting, generationError, resume, messages, retryMessage]);

  return {
    messages,
    allMessages: tree.all,
    streamingParts,
    isGenerating,
    generationError,
    saveError,
    stop,
    isCompacting,
    compactionError: failedCompaction?.error ?? null,
    tokenUsage,
    addUserMessage,
    editMessage,
    deleteMessage,
    retryMessage,
    retryGeneration,
    compactMessages,
    retryCompaction,
    showBranch,
  };
}
