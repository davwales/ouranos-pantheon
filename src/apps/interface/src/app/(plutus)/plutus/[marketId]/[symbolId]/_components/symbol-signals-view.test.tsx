import {
  type GetSymbolSignalHistoryResponse,
  plutusApi,
  type SignalHistoryResponse,
} from "@/app/(plutus)/_api/plutus";
import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { SymbolSignalsView } from "./symbol-signals-view";

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getSymbolSignalHistory: vi.fn() },
}));

function response(currentValue: number | null): GetSymbolSignalHistoryResponse {
  const signal: SignalHistoryResponse = {
    type: "Rsi",
    label: "RSI",
    description: "Relative strength index.",
    intents: ["Buy"],
    currentValue,
    direction: currentValue === null ? null : "Bullish",
    strength: currentValue === null ? null : "Strong",
    history: [],
  };

  return {
    symbolId: "symbol",
    symbolName: "Symbol",
    signals: [signal],
    summary: {
      aggregatedScore: currentValue ?? 0,
      bullishCount: currentValue === null ? 0 : 1,
      bearishCount: 0,
      neutralCount: 0,
      isFlipFavourable: false,
      isMerchFavourable: false,
    },
  };
}

describe("SymbolSignalsView", () => {
  beforeEach(() => {
    vi.mocked(plutusApi.getSymbolSignalHistory).mockReset();
  });

  it("shows the summary when a signal is current", async () => {
    vi.mocked(plutusApi.getSymbolSignalHistory).mockResolvedValue(response(0.7));

    render(<SymbolSignalsView symbolId="symbol" />);

    expect(await screen.findByText("Aggregated Score")).toBeInTheDocument();
  });

  it("replaces the summary with a notice when no signal is current", async () => {
    vi.mocked(plutusApi.getSymbolSignalHistory).mockResolvedValue(response(null));

    render(<SymbolSignalsView symbolId="symbol" />);

    expect(await screen.findByText(/^No current signals\./)).toBeInTheDocument();
    expect(screen.queryByText("Aggregated Score")).not.toBeInTheDocument();
  });
});
