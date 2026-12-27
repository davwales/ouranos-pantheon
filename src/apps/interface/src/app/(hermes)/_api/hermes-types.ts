import { type AssistantEvent, type AssistantToolStatus } from "@/lib/api/assistant-types";

export type Persona = {
  id: string;
  name: string;
  description: string;
  personality?: string | null;
  scenario?: string | null;
  isDefault: boolean;
  isPublic: boolean;
  createdAt?: string;
  updatedAt?: string;
};

export type ModelConfig = {
  id: string;
  name: string;
  modelIdentifier: string;
  systemPrompt: string;
  temperature?: number | null;
  maxTokens?: number | null;
  defaultToolSetId: string | null;
  contextWindow?: number | null;
  isDefault: boolean;
  isPublic: boolean;
  isUnavailable: boolean;
  createdAt?: string;
  updatedAt?: string;
};

export type AvailableModel = {
  id: string;
  modelIdentifier: string;
  ownedBy: string;
};

export type ReasoningEffort = "None" | "Low" | "Medium" | "High";

export type MessagePart =
  | { $type: "reasoning"; content: string }
  | { $type: "text"; content: string }
  | {
      $type: "toolCall";
      callId: string;
      name: string;
      arguments: string;
      status: AssistantToolStatus;
      output: string;
      isTruncated: boolean;
      durationMs?: number | null;
    }
  | ImageMessagePart
  | { $type: "toolLimit"; rounds: number };

export type ImageMessagePart = {
  $type: "image";
  imageId: string;
  width: number;
  height: number;
  altText: string;
};

/**
 * One message of a conversation. Messages form a tree: each names the message it follows, and
 * messages that share a parent are alternative branches. The client chooses the id.
 */
export type MessageInput = {
  id: string;
  parentId: string | null;
  role: Role;
  content: string;
  sortOrder?: number;
  parts?: MessagePart[];
};

export type CompletionToolCallInput = {
  callId: string;
  name: string;
  arguments: string;
  output: string;
  imageId?: string;
};

export type CompletionMessageInput = {
  role: Role;
  content: string;
  toolCalls?: CompletionToolCallInput[];
  images?: ImageMessagePart[];
};

export type UploadImageInput = {
  /** Base64, without a data URL prefix. */
  content: string;
  width: number;
  height: number;
};

export type ImageDetails = {
  id: string;
  width: number;
  height: number;
  prompt: string;
  model: string;
  seed: number | null;
  sourceImageId: string | null;
  createdAt: string;
};

export type PersonaInput = {
  name: string;
  description: string;
  personality?: string | null;
  scenario?: string | null;
};

export type ModelInput = {
  modelIdentifier: string;
  systemPrompt: string;
  temperature?: number | null;
  maxTokens?: number | null;
};

export type TraitInput = {
  name: string;
  content: string;
};

export type ConversationInput = {
  model: ModelInput;
  persona: PersonaInput;
  messages: CompletionMessageInput[];
  traits?: TraitInput[];
  reasoningEffort?: ReasoningEffort | null;
  loraIds?: string[];
  toolSetId?: string | null;
};

export type GenerateCompletionInput = {
  conversation: ConversationInput;
  conversationId?: string;
  /** Required with a conversation id: where the turn is saved among the conversation's messages. */
  turn?: CompletionTurnInput;
};

export type CompletionTurnInput = {
  /** The message the reply answers, the chat's last, saved under parentId unless it already is. */
  messageId: string;
  parentId: string | null;
  replyId: string;
};

export type FolderSummary = {
  id: string;
  name: string;
  isPublic: boolean;
  parentFolderId: string | null;
  conversationCount: number;
  subfolderCount: number;
  createdAt: string;
  updatedAt: string;
};

export type ConversationSummary = {
  id: string;
  name: string;
  isPublic: boolean;
  folderId: string | null;
  createdAt: string;
  updatedAt: string;
};

export type SavedConversationPersona = {
  id: string;
  name: string;
  description: string;
  personality?: string | null;
  scenario?: string | null;
};

export type SavedConversationModel = {
  id: string;
  name: string;
  modelIdentifier: string;
  systemPrompt: string;
  temperature?: number | null;
  maxTokens?: number | null;
  defaultToolSetId: string | null;
  contextWindow?: number | null;
};

export type SavedConversationTrait = {
  id: string;
  name: string;
  content: string;
};

export type SavedConversationLora = {
  id: string;
  name: string;
  identifier: string;
  weight: number;
};

export type SavedConversationMessage = {
  id: string;
  parentId: string | null;
  content: string;
  role: Role;
  sortOrder: number;
  parts: MessagePart[];
};

export type SavedConversation = {
  id: string;
  name: string;
  isPublic: boolean;
  folderId: string | null;
  reasoningEffort: ReasoningEffort | null;
  toolSetId: string | null;
  persona: SavedConversationPersona;
  model: SavedConversationModel;
  traits: SavedConversationTrait[];
  loras: SavedConversationLora[];
  /** Every message on any branch, each after its parent. */
  messages: SavedConversationMessage[];
  /** The message whose branch is shown; while a reply is generated, the message being answered. */
  activeMessageId: string | null;
  tokenUsage?: {
    inputTokens: number;
    outputTokens: number;
    totalTokens: number;
  } | null;
  createdAt: string;
  updatedAt: string;
  /** A reply is being generated right now; follow it with streamRun. */
  hasActiveRun: boolean;
};

export type CompactConversationInput = {
  conversationId?: string;
  modelIdentifier: string;
  personaName: string;
  personaDescription: string;
  messages: MessageInput[];
  /** For a saved conversation: the id the client gave the summary. */
  summaryMessageId?: string;
  /** For a saved conversation: the message the summary follows, the branch's last. */
  parentMessageId?: string | null;
};

export type CompactChunk =
  | { $type: "content"; content: string }
  | {
      $type: "usage";
      inputTokens: number;
      outputTokens: number;
      totalTokens: number;
    }
  | {
      $type: "complete";
      summaryMessageId: string | null;
    }
  | { $type: "error"; message: string };

export type CreateConversationInput = {
  personaId: string;
  modelConfigId: string;
  traitIds: string[];
  messages: MessageInput[];
  activeMessageId?: string | null;
  name?: string;
  isPublic?: boolean;
  folderId?: string | null;
  inputTokenCount?: number | null;
  outputTokenCount?: number | null;
  totalTokenCount?: number | null;
  reasoningEffort?: ReasoningEffort | null;
  loraIds?: string[];
  toolSetId?: string | null;
};

export type UpdateConversationInput = {
  /** Omit to keep the current name, e.g. one generated after the conversation was saved. */
  name?: string;
  personaId: string;
  modelConfigId: string;
  traitIds: string[];
  isPublic: boolean;
  folderId: string | null;
  /** Omit to keep showing the same branch. */
  activeMessageId?: string | null;
  reasoningEffort?: ReasoningEffort | null;
  loraIds?: string[];
  toolSetId: string | null;
};

export type UpdateMessageInput = Pick<MessageInput, "content" | "parts">;

export type CompletionChunk = AssistantEvent;

export type UpdateFolderInput = {
  name: string;
  isPublic: boolean;
  parentFolderId?: string | null;
};

export enum Role {
  System = "System",
  User = "User",
  Assistant = "Assistant",
  Summary = "Summary",
}

export type Trait = {
  id: string;
  name: string;
  content: string;
  isPublic: boolean;
  createdAt?: string;
  updatedAt?: string;
};

export type Lora = {
  id: string;
  name: string;
  identifier: string;
  weight: number;
  isPublic: boolean;
  triggerPhrase: string | null;
  isUnavailable: boolean;
  isIncompatible: boolean;
};

export type SaveLoraInput = Pick<
  Lora,
  "name" | "identifier" | "weight" | "isPublic" | "triggerPhrase"
>;

export type AvailableLora = {
  id: string;
  identifier: string;
  title: string | null;
  compatClass: string | null;
  defaultWeight: number | null;
  triggerPhrase: string | null;
  usageHint: string | null;
  isCompatible: boolean;
};

export type ToolSource = "Native";

export type AvailableTool = {
  source: ToolSource;
  name: string;
  description: string;
};

export type ToolSetToolInput = {
  source: ToolSource;
  name: string;
  additionalDescription?: string | null;
};

export type ToolSetTool = {
  source: ToolSource;
  name: string;
  additionalDescription: string | null;
  isAvailable: boolean;
};

export type ToolSetSummary = {
  id: string;
  name: string;
  description: string | null;
  tools: ToolSetTool[];
  isPublic: boolean;
};

/** A tool set's overrides of the tool loop's limits; null keeps the default. */
export type ToolLimits = {
  maxToolRounds: number | null;
  maxToolCallsPerRound: number | null;
  maxToolOutputCharacters: number | null;
};

export type ToolSet = ToolSetSummary & {
  instructions: string | null;
  limits: ToolLimits;
};

export type SaveToolSetInput = {
  name: string;
  description?: string | null;
  instructions?: string | null;
  tools: ToolSetToolInput[];
  isPublic: boolean;
  limits: ToolLimits;
};
