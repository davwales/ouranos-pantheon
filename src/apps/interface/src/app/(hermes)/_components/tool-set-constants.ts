import { type ToolLimits, type ToolSetSummary, type ToolSource } from "@/app/(hermes)/_api/hermes";

export const MAX_TOOL_SET_INSTRUCTIONS_LENGTH = 1000;
export const MAX_TOOL_ADDITIONAL_DESCRIPTION_LENGTH = 500;

// Mirror ToolLimits and ModelDefaults on the server.
export const TOOL_LIMIT_FIELDS = [
  {
    key: "maxToolRounds",
    label: "Tool rounds",
    hint: "How many times a reply may go back to its tools.",
    min: 1,
    max: 20,
    fallback: 3,
  },
  {
    key: "maxToolCallsPerRound",
    label: "Tool calls per round",
    hint: "Calls beyond this in one round are skipped.",
    min: 1,
    max: 20,
    fallback: 4,
  },
  {
    key: "maxToolOutputCharacters",
    label: "Tool output characters",
    hint: "Longer tool output is cut before the model reads it.",
    min: 200,
    max: 100_000,
    fallback: 1500,
  },
] as const satisfies readonly {
  key: keyof ToolLimits;
  label: string;
  hint: string;
  min: number;
  max: number;
  fallback: number;
}[];

export const NO_TOOL_LIMITS: ToolLimits = {
  maxToolRounds: null,
  maxToolCallsPerRound: null,
  maxToolOutputCharacters: null,
};

export const TOOL_SOURCE_LABELS: Record<ToolSource, string> = {
  Native: "Native",
};

export function toolKey(tool: { source: ToolSource; name: string }): string {
  return `${tool.source}:${tool.name}`;
}

export const GENERATE_IMAGE_TOOL = "generate_image";
export const ANIMATE_IMAGE_TOOL = "animate_image";

export function toolSetEnables(
  toolSet: ToolSetSummary | undefined,
  name: string,
): boolean {
  return (
    toolSet?.tools.some(
      (t) => t.source === "Native" && t.name === name && t.isAvailable,
    ) ?? false
  );
}
