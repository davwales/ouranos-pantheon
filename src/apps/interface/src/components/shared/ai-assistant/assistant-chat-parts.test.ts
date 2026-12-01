import {
  actionOutcome,
  applyEvent,
  finishParts,
  textOf,
  type AssistantChatPart,
  type StreamedAssistantEvent,
} from "@/components/shared/ai-assistant/assistant-chat-parts";
import { describe, expect, it } from "vitest";

function run(...events: StreamedAssistantEvent[]): AssistantChatPart[] {
  return events.reduce<AssistantChatPart[]>(
    (parts, event, i) => applyEvent(parts, event, i * 100, `p${i}`),
    [],
  );
}

describe("assistant chat parts", () => {
  it("applyEvent_WhenReasoningAndContentStream_ShouldMergeRunsAndCloseReasoningWhenTextStarts", () => {
    // Arrange & Act
    const parts = run(
      { $type: "reasoning", content: "Let me" },
      { $type: "reasoning", content: " think" },
      { $type: "content", content: "Hello" },
      { $type: "content", content: " there" },
    );

    // Assert
    expect(parts).toEqual([
      { kind: "reasoning", id: "p0", content: "Let me think", startedAt: 0, endedAt: 200 },
      { kind: "text", id: "p2", content: "Hello there" },
    ]);
  });

  it("applyEvent_WhenAToolSettles_ShouldRecordItsOutcomeAndDuration", () => {
    // Arrange & Act
    const parts = run(
      { $type: "tool", callId: "c1", name: "get_signals", arguments: "{}" },
      {
        $type: "toolResult",
        callId: "c1",
        status: "Skipped",
        output: "Skipped.",
        isTruncated: true,
        durationMs: 40,
      },
    );

    // Assert
    expect(parts).toEqual([
      {
        kind: "tool",
        id: "p0",
        callId: "c1",
        name: "get_signals",
        arguments: "{}",
        status: "skipped",
        output: "Skipped.",
        isTruncated: true,
        startedAt: 0,
        endedAt: 100,
        durationMs: 40,
      },
    ]);
  });

  it("applyEvent_WhenCallIdsRepeatAcrossRounds_ShouldSettleTheNewestCall", () => {
    // Arrange & Act
    const parts = run(
      { $type: "tool", callId: "c1", name: "first", arguments: "{}" },
      { $type: "toolResult", callId: "c1", status: "Completed", output: "1", isTruncated: false, durationMs: 0 },
      { $type: "tool", callId: "c1", name: "second", arguments: "{}" },
      { $type: "toolResult", callId: "c1", status: "Failed", output: "2", isTruncated: false, durationMs: 0 },
    );

    // Assert
    expect(parts.map((part) => part.kind === "tool" && part.status)).toEqual([
      "completed",
      "failed",
    ]);
  });

  it("applyEvent_WhenAToolProposesAnAction_ShouldReplaceTheToolWithTheAction", () => {
    // Arrange & Act
    const parts = run(
      { $type: "tool", callId: "c1", name: "add_note", arguments: '{"text":"A"}' },
      { $type: "action", callId: "c1", name: "add_note", action: { text: "A" } },
      { $type: "toolResult", callId: "c1", status: "Completed", output: "Proposed", isTruncated: false, durationMs: 0 },
    );

    // Assert
    expect(parts).toEqual([
      {
        kind: "action",
        id: "p1",
        callId: "c1",
        name: "add_note",
        action: { text: "A" },
        status: "proposed",
        arguments: '{"text":"A"}',
        output: "Proposed",
        isTruncated: false,
      },
    ]);
  });

  it("applyEvent_WhenAnActionHasNoCall_ShouldAppendIt", () => {
    // Arrange & Act
    const parts = run(
      { $type: "reasoning", content: "Hmm" },
      { $type: "action", callId: "c9", name: "add_note", action: {} },
    );

    // Assert
    expect(parts).toEqual([
      { kind: "reasoning", id: "p0", content: "Hmm", startedAt: 0, endedAt: 100 },
      expect.objectContaining({ kind: "action", callId: "c9", arguments: "" }),
    ]);
  });

  it("applyEvent_WhenAResultHasNoCall_ShouldIgnoreIt", () => {
    // Arrange & Act
    const parts = run(
      { $type: "content", content: "Hi" },
      { $type: "toolResult", callId: "c1", status: "Completed", output: "1", isTruncated: false, durationMs: 0 },
    );

    // Assert
    expect(parts).toEqual([{ kind: "text", id: "p0", content: "Hi" }]);
  });

  it("finishParts_ShouldCloseReasoningAndCancelRunningTools", () => {
    // Arrange
    const parts = run(
      { $type: "tool", callId: "c1", name: "get_signals", arguments: "{}" },
      { $type: "reasoning", content: "Hmm" },
    );

    // Act
    const finished = finishParts(parts, 500);

    // Assert
    expect(finished).toEqual([
      expect.objectContaining({ kind: "tool", status: "cancelled", endedAt: 500 }),
      expect.objectContaining({ kind: "reasoning", endedAt: 500 }),
    ]);
  });

  it("textOf_ShouldJoinTheTextParts", () => {
    // Arrange
    const parts = run(
      { $type: "content", content: "One" },
      { $type: "tool", callId: "c1", name: "t", arguments: "{}" },
      { $type: "content", content: "Two" },
    );

    // Act & Assert
    expect(textOf(parts)).toBe("One\n\nTwo");
  });

  it("actionOutcome_ShouldMapEveryStatus", () => {
    // Act & Assert
    expect(
      (["proposed", "applying", "applied", "rejected", "failed"] as const).map(actionOutcome),
    ).toEqual(["Pending", "Pending", "Applied", "Rejected", "Failed"]);
  });

  it("applyEvent_WhenAToolDeliversAnImage_ShouldAddAnImagePartAndLeaveTheTextAlone", () => {
    // Arrange & Act
    const parts = run(
      { $type: "tool", callId: "c1", name: "generate_image", arguments: "{}" },
      {
        $type: "toolResult",
        callId: "c1",
        status: "Completed",
        output: "Generated.",
        isTruncated: false, durationMs: 0,
      },
      {
        $type: "image",
        callId: "c1",
        image: { id: "img-1", url: "/api/hermes/images/img-1", width: 64, height: 32, altText: "A fox" },
      },
      { $type: "content", content: "Here it is." },
    );

    // Assert
    expect(parts[1]).toEqual({
      kind: "image",
      id: "p2",
      callId: "c1",
      imageId: "img-1",
      url: "/api/hermes/images/img-1",
      width: 64,
      height: 32,
      altText: "A fox",
    });
    expect(textOf(parts)).toBe("Here it is.");
  });

  it("applyEvent_WhenAToolReportsProgress_ShouldShowTheLatestAndDropItWithTheResult", () => {
    // Arrange
    const call = { $type: "tool", callId: "c1", name: "generate_image", arguments: "{}" } as const;
    const preview = "data:image/png;base64,AA==";

    // Act
    const running = run(
      call,
      { $type: "toolProgress", callId: "c1", progress: { stage: "Generating", fraction: 0.4, previewUrl: preview } },
      { $type: "toolProgress", callId: "c1", progress: { stage: "Generating", fraction: 0.6, previewUrl: null } },
    );
    const settled = applyEvent(
      running,
      { $type: "toolResult", callId: "c1", status: "Completed", output: "Done.", isTruncated: false, durationMs: 5 },
      300,
      "p3",
    );

    // Assert
    expect(running[0]).toEqual(
      expect.objectContaining({
        status: "running",
        progress: { stage: "Generating", fraction: 0.6, previewUrl: preview },
      }),
    );
    expect(settled[0]).toEqual(expect.objectContaining({ status: "completed", progress: undefined }));
  });

  it("applyEvent_WhenToolRoundsRunOut_ShouldAddALimitPart", () => {
    // Act
    const parts = run(
      { $type: "reasoning", content: "One more." },
      { $type: "toolLimit", rounds: 3 },
    );

    // Assert
    expect(parts[0]).toEqual(expect.objectContaining({ kind: "reasoning", endedAt: 100 }));
    expect(parts[1]).toEqual({ kind: "toolLimit", id: "p1", rounds: 3 });
  });
});
