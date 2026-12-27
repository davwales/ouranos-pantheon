import { useBreadcrumbStore } from "@/stores/breadcrumb-store";
import { beforeEach, describe, expect, it } from "vitest";

describe("useBreadcrumbStore", () => {
  beforeEach(() => {
    useBreadcrumbStore.setState({ labels: {}, switchers: {} });
  });

  it("WhenLabelSet_ShouldStoreLabelForSegment", () => {
    // Arrange & Act
    useBreadcrumbStore.getState().setLabel("abc", "Sandbox Market");

    // Assert
    expect(useBreadcrumbStore.getState().labels).toEqual({ abc: "Sandbox Market" });
  });

  it("WhenSwitcherCleared_ShouldKeepTheOthers", () => {
    // Arrange
    const { setSwitcher, clearSwitcher } = useBreadcrumbStore.getState();
    setSwitcher("abc", "first");
    setSwitcher("def", "second");

    // Act
    clearSwitcher("abc");

    // Assert
    expect(useBreadcrumbStore.getState().switchers).toEqual({ def: "second" });
  });
});
