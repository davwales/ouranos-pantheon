import { type SignalHistoryResponse } from "@/app/(plutus)/_api/plutus";
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { SignalCard } from "./signal-card";

function signal(overrides: Partial<SignalHistoryResponse> = {}): SignalHistoryResponse {
  return {
    type: "Rsi",
    label: "RSI",
    description: "Relative strength index.",
    intents: ["Buy"],
    currentValue: 0.7,
    direction: "Bullish",
    strength: "Strong",
    history: [{ value: 0.7, computedAt: new Date().toISOString() }],
    ...overrides,
  };
}

describe("SignalCard", () => {
  it("shows the value and its reading while the signal is current", () => {
    render(<SignalCard signal={signal()} />);

    expect(screen.getByText("+0.70")).toBeInTheDocument();
    expect(screen.getByText("Strong · Bullish")).toBeInTheDocument();
  });

  it("says when the last value was computed instead of showing it as current", () => {
    const sixDaysAgo = new Date(Date.now() - 6 * 24 * 60 * 60 * 1000).toISOString();

    render(
      <SignalCard
        signal={signal({
          currentValue: null,
          direction: null,
          strength: null,
          history: [{ value: 0.7, computedAt: sixDaysAgo }],
        })}
      />,
    );

    expect(
      screen.getByText("No current signal, last computed 6 days ago"),
    ).toBeInTheDocument();
    expect(screen.queryByText("+0.70")).not.toBeInTheDocument();
  });

  it("shows no date for a signal that was never computed", () => {
    render(
      <SignalCard
        signal={signal({ currentValue: null, direction: null, strength: null, history: [] })}
      />,
    );

    expect(screen.getByText("No current signal")).toBeInTheDocument();
  });
});
