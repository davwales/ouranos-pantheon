import { GuardedLink } from "@/components/shared/guarded-link";
import { render, screen } from "@testing-library/react";
import { type ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

type NavigateEvent = { preventDefault: () => void };

const confirmLeave = vi.hoisted(() => vi.fn());
const navigate = vi.hoisted(() => ({
  current: undefined as ((event: NavigateEvent) => void) | undefined,
}));

vi.mock("@/hooks/use-unsaved-changes-guard", () => ({ confirmLeave }));
vi.mock("next/link", () => ({
  default: ({
    href,
    children,
    onNavigate,
  }: {
    href: string;
    children: ReactNode;
    onNavigate: (event: NavigateEvent) => void;
  }) => {
    navigate.current = onNavigate;
    return <a href={href}>{children}</a>;
  },
}));

describe("GuardedLink", () => {
  beforeEach(() => {
    confirmLeave.mockReset();
  });

  it.each([
    { answer: true, cancelled: 0 },
    { answer: false, cancelled: 1 },
  ])("WhenLeavingIsConfirmed_$answer_ShouldCancel_$cancelled", ({ answer, cancelled }) => {
    // Arrange
    confirmLeave.mockReturnValue(answer);
    const preventDefault = vi.fn();
    render(<GuardedLink href="/hermes/chat">Chat</GuardedLink>);

    // Act
    navigate.current?.({ preventDefault });

    // Assert
    expect(screen.getByRole("link", { name: "Chat" })).toHaveAttribute("href", "/hermes/chat");
    expect(preventDefault).toHaveBeenCalledTimes(cancelled);
  });
});
