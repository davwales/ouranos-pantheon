"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useStreamingMessage } from "@/hooks/use-streaming-message";
import { ApiError } from "@/lib/api-client";
import { hermesApi, streamCompletion, streamCompact, streamRun } from "@/lib/api/hermes";
import {
  type CompletionChunk,
  type ImageMessagePart,
  type MessageInput,
  type ReasoningEffort,
  Role,
} from "@/lib/api/hermes-types";
import { type LoraFormInput, TraitFormInput } from "@/app/(hermes)/hermes/types";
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
} from "@/app/(hermes)/hermes/components/message-parts";
import { generateID } from "@/lib/utils";

const FALLBACK_ERROR = "The response could not be generated. Please try again.";
const LOST_ERROR =
  "The connection was lost. Retry or reload the page to pick the reply up again.";

/** A message with a client-side id that stays stable while it streams and when it is edited. */
export type ChatMessage = MessageInput & { clientId: string };

export function toChatMessage(message: MessageInput): ChatMessage {
  return { ...message, clientId: generateID() };
}

export function toMessageInput({ clientId: _clientId, ...message }: ChatMessage): MessageInput {
  return message;
}

export type TokenUsage = {
  inputTokens: number;
  outputTokens: number;
  totalTokens: number;
};

export function useMessageController(params: {
  initialMessages: MessageInput[];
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
  onMessagesPersist?: (messages: MessageInput[]) => void;
}): {
  messages: ChatMessage[];
  streamingParts: AssistantChatPart[] | null;
  isGenerating: boolean;
  generationError: string | null;
  stop: () => void;
  isCompacting: boolean;
  compactionError: string | null;
  tokenUsage: TokenUsage | null;
  addUserMessage: (content: string, image?: ImageMessagePart) => Promise<void>;
  updateMessageContent: (index: number, content: string) => void;
  deleteMessage: (index: number) => void;
  retryMessage: (index: number) => Promise<void>;
  retryGeneration: () => Promise<void>;
  compactMessages: (messagesToCompact: ChatMessage[]) => Promise<void>;
  setMessages: React.Dispatch<React.SetStateAction<ChatMessage[]>>;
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
    onMessagesPersist,
  } = params;

  const [messages, setMessages] = useState<ChatMessage[]>(() =>
    initialMessages.map(toChatMessage),
  );
  const [isCompacting, setIsCompacting] = useState(false);
  const [compactionError, setCompactionError] = useState<string | null>(null);
  const [tokenUsage, setTokenUsage] = useState<TokenUsage | null>(
    initialTokenUsage,
  );

  const [streamingParts, setStreamingParts] = useState<AssistantChatPart[] | null>(null);
  const [generationError, setGenerationError] = useState<string | null>(null);
  const abortRef = useRef<AbortController | null>(null);
  const isResumingRef = useRef(false);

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
      open: (signal: AbortSignal) => AsyncGenerator<CompletionChunk>,
    ): Promise<unknown> => {
      const controller = new AbortController();
      abortRef.current = controller;
      const clientId = generateID();
      setGenerationError(null);
      setStreamingParts([]);
      setMessages((prev) => [...prev, { clientId, role: Role.Assistant, content: "" }]);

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

      setMessages((prev) => {
        const updated = prev.slice(0, -1);
        return isAnswered
          ? [
              ...updated,
              { clientId, role: Role.Assistant, content, parts: toMessageParts(finished) },
            ]
          : updated;
      });

      setGenerationError(failure);
      setStreamingParts(null);
      return broken;
    },
    [onTokenUsageChange, onSystemPromptChange],
  );

  // A saved conversation's turn runs on the server whether or not anyone is watching. After a
  // reload or a lost connection the saved messages are the truth again, and a turn that is
  // still running is followed from its start.
  const resume = useCallback(async () => {
    if (!conversationId || isResumingRef.current) return;

    isResumingRef.current = true;
    try {
      while (true) {
        const saved = await hermesApi.getConversation(conversationId);
        setMessages(saved.messages.map(toChatMessage));
        setTokenUsage(saved.tokenUsage ?? null);
        setGenerationError(null);

        if (!saved.hasActiveRun) return;

        const broken = await followReply((signal) => streamRun(conversationId, signal));
        if (!broken) return;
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

  const generateCompletion = useCallback(
    async (currentMessages: ChatMessage[]) => {
      if (isGenerating) return;

      const broken = await followReply((signal) =>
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
              ? { conversationId, messageCount: currentMessages.length }
              : {}),
          },
          signal,
        ),
      );

      // The server answered with an error when it is an ApiError; anything else is the
      // connection, and the turn is still running.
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
    if (conversationId) {
      hermesApi.stopRun(conversationId).catch(() => abortRef.current?.abort());
    } else {
      abortRef.current?.abort();
    }
  }, [conversationId]);

  const addUserMessage = useCallback(
    async (content: string, image?: ImageMessagePart) => {
      if (!content.trim() || isCompacting || isGenerating) return;

      const userMessage = toChatMessage(
        image ? { role: Role.User, content, parts: [image] } : { role: Role.User, content },
      );
      const updatedMessages = [...messages, userMessage];
      setMessages(updatedMessages);
      await generateCompletion(updatedMessages);
    },
    [messages, isCompacting, isGenerating, generateCompletion],
  );

  const updateMessageContent = useCallback(
    (index: number, content: string) => {
      setMessages((prev) => {
        const updatedMessages = [...prev];
        const message = updatedMessages[index];
        updatedMessages[index] = {
          ...message,
          content,
          parts: withEditedText(message.parts, content),
        };
        if (conversationId) {
          onMessagesPersist?.(updatedMessages.map(toMessageInput));
        }
        return updatedMessages;
      });
    },
    [conversationId, onMessagesPersist],
  );

  const deleteMessage = useCallback(
    (index: number) => {
      setMessages((prev) => {
        const updatedMessages =
          prev[index].role === Role.Summary
            ? prev.filter((_, i) => i !== index)
            : prev.filter((_, i) => i < index);
        if (conversationId) {
          onMessagesPersist?.(updatedMessages.map(toMessageInput));
        }
        return updatedMessages;
      });
    },
    [conversationId, onMessagesPersist],
  );

  const compactMessages = useCallback(async (messagesToCompact: ChatMessage[]) => {
    if (isCompacting || isGenerating) return;

    const compactableMessages = messagesToCompact.filter(
      (m) => m.role === Role.User || m.role === Role.Assistant,
    );
    if (compactableMessages.length === 0) return;

    setIsCompacting(true);
    setCompactionError(null);

    const summaryMessage = toChatMessage({ role: Role.Summary, content: "" });
    setMessages((prev) => [...prev, summaryMessage]);

    const failCompaction = (message: string) => {
      setMessages((prev) =>
        prev.at(-1)?.role === Role.Summary ? prev.slice(0, -1) : prev,
      );
      setCompactionError(message);
      setIsCompacting(false);
    };

    await startStream({
      generator: () =>
        streamCompact({
          ...(conversationId ? { conversationId } : {}),
          modelIdentifier: model.modelIdentifier,
          personaName: persona.name,
          personaDescription: persona.description,
          messages: messagesToCompact.map(toMessageInput),
        }),
      chunkHandlers: {
        onContent: (content) => {
          setMessages((prev) => {
            const updated = [...prev];
            updated[updated.length - 1] = {
              ...updated[updated.length - 1],
              content: updated[updated.length - 1].content + content,
            };
            return updated;
          });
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
        onComplete: () => {
          setIsCompacting(false);
        },
        onErrorMessage: (message) => {
          failCompaction(message);
        },
      },
      onError: (error) => {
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

  // Retrying a reply or a summary replaces it. Retrying a user message asks again for the reply
  // it never got, keeping the message itself.
  const retryMessage = useCallback(
    async (index: number) => {
      const isUser = messages[index].role === Role.User;
      const updatedMessages = messages.slice(0, isUser ? index + 1 : index);
      setMessages(updatedMessages);

      if (messages[index].role === Role.Summary) {
        await compactMessages(updatedMessages);
        return;
      }

      await generateCompletion(updatedMessages);
    },
    [messages, compactMessages, generateCompletion],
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
    streamingParts,
    isGenerating,
    generationError,
    stop,
    isCompacting,
    compactionError,
    tokenUsage,
    addUserMessage,
    updateMessageContent,
    deleteMessage,
    retryMessage,
    retryGeneration,
    compactMessages,
    setMessages,
  };
}
