import {
  type MessageTree,
  append,
  branchOf,
  latestLeafOf,
  prune,
  siblingsOf,
  splice,
  update,
} from "@/app/(hermes)/_components/message-tree";
import { type MessageInput, Role } from "@/app/(hermes)/_api/hermes-types";
import { describe, expect, it } from "vitest";

function message(id: string, parentId: string | null, role = Role.User): MessageInput {
  return { id, parentId, role, content: id };
}

// hello ─ first ─ more
//       └ second
const ALL = [
  message("hello", null),
  message("first", "hello", Role.Assistant),
  message("more", "first"),
  message("second", "hello", Role.Assistant),
];

function ids(messages: MessageInput[]) {
  return messages.map((m) => m.id);
}

describe("branchOf", () => {
  it("ShouldFollowParentsFromTheLeafToTheFirstMessage", () => {
    // Act
    const branch = branchOf({ all: ALL, leafId: "more" });

    // Assert
    expect(ids(branch)).toEqual(["hello", "first", "more"]);
  });

  it("WhenNothingIsShown_ShouldBeEmpty", () => {
    // Act & Assert
    expect(branchOf({ all: ALL, leafId: null })).toEqual([]);
  });
});

describe("siblingsOf", () => {
  it("ShouldListTheAlternativesInTheOrderTheyWereWritten", () => {
    // Act & Assert
    expect(ids(siblingsOf(ALL, ALL[3]))).toEqual(["first", "second"]);
    expect(ids(siblingsOf(ALL, ALL[0]))).toEqual(["hello"]);
  });
});

describe("latestLeafOf", () => {
  it("ShouldTakeTheNewestAlternativeAtEveryFork", () => {
    // Act & Assert
    expect(latestLeafOf(ALL, "hello")).toBe("second");
    expect(latestLeafOf(ALL, "first")).toBe("more");
    expect(latestLeafOf(ALL, null)).toBe("second");
    expect(latestLeafOf([], null)).toBeNull();
  });
});

describe("append", () => {
  it("ShouldAddTheMessageUnderTheLeafAndShowIt", () => {
    // Act
    const tree = append({ all: ALL, leafId: "hello" }, { id: "third", role: Role.Assistant, content: "" });

    // Assert
    expect(tree.leafId).toBe("third");
    expect(ids(siblingsOf(tree.all, tree.all[4]))).toEqual(["first", "second", "third"]);
  });
});

describe("update", () => {
  it("ShouldChangeOnlyTheNamedMessage", () => {
    // Act
    const tree = update({ all: ALL, leafId: "more" }, "first", { content: "edited" });

    // Assert
    expect(tree.all.map((m) => m.content)).toEqual(["hello", "edited", "more", "second"]);
    expect(tree.leafId).toBe("more");
  });
});

describe("prune", () => {
  it("WhenTheShownBranchIsRemoved_ShouldShowTheNewestAlternative", () => {
    // Act
    const tree = prune({ all: ALL, leafId: "more" }, "first");

    // Assert
    expect(ids(tree.all)).toEqual(["hello", "second"]);
    expect(tree.leafId).toBe("second");
  });

  it("WhenThereIsNoAlternative_ShouldShowTheConversationUpToTheMessage", () => {
    // Act
    const tree = prune({ all: ALL, leafId: "more" }, "more");

    // Assert
    expect(tree.leafId).toBe("first");
  });

  it("WhenAnotherBranchIsRemoved_ShouldKeepShowingTheSameOne", () => {
    // Act
    const tree = prune({ all: ALL, leafId: "second" }, "first");

    // Assert
    expect(ids(tree.all)).toEqual(["hello", "second"]);
    expect(tree.leafId).toBe("second");
  });

  it("WhenTheOnlyFirstMessageIsRemoved_ShouldLeaveNothing", () => {
    // Act
    const tree: MessageTree = prune({ all: ALL, leafId: "second" }, "hello");

    // Assert
    expect(tree).toEqual({ all: [], leafId: null });
  });
});

describe("splice", () => {
  it("ShouldMoveWhatFollowedTheMessageUnderItsParent", () => {
    // Act
    const tree = splice({ all: ALL, leafId: "more" }, "first");

    // Assert
    expect(ids(branchOf(tree))).toEqual(["hello", "more"]);
    expect(ids(tree.all)).toEqual(["hello", "more", "second"]);
  });
});
