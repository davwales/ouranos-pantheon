import { BranchSwitcher } from "@/app/(hermes)/hermes/components/branch-switcher";
import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

describe("BranchSwitcher", () => {
  it("ShouldShowThePositionAndStepBothWays", () => {
    // Arrange
    const onPrevious = vi.fn();
    const onNext = vi.fn();
    render(<BranchSwitcher position={2} count={3} onPrevious={onPrevious} onNext={onNext} />);

    // Act
    fireEvent.click(screen.getByRole("button", { name: "Previous branch" }));
    fireEvent.click(screen.getByRole("button", { name: "Next branch" }));

    // Assert
    expect(screen.getByText("2/3")).toBeInTheDocument();
    expect(onPrevious).toHaveBeenCalledOnce();
    expect(onNext).toHaveBeenCalledOnce();
  });

  it("WhenAtAnEnd_ShouldNotStepPastIt", () => {
    // Arrange & Act
    render(<BranchSwitcher position={1} count={2} onPrevious={vi.fn()} onNext={vi.fn()} />);

    // Assert
    expect(screen.getByRole("button", { name: "Previous branch" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Next branch" })).toBeEnabled();
  });

  it("WhenDisabled_ShouldNotStepAtAll", () => {
    // Arrange & Act
    render(
      <BranchSwitcher position={2} count={3} disabled onPrevious={vi.fn()} onNext={vi.fn()} />,
    );

    // Assert
    expect(screen.getByRole("button", { name: "Previous branch" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Next branch" })).toBeDisabled();
  });
});
