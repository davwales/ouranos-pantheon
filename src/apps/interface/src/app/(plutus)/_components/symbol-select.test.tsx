import { type SelectedSymbol, SymbolSelect } from "@/app/(plutus)/_components/symbol-select";
import { type Symbol, plutusApi } from "@/app/(plutus)/_api/plutus";
import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getAllSymbols: vi.fn() },
}));

const onChange = vi.fn();

function Field({ initial = null }: { initial?: SelectedSymbol | null }) {
  const [value, setValue] = useState(initial);
  return (
    <SymbolSelect
      marketId="market-1"
      value={value}
      onChange={(symbol) => {
        onChange(symbol);
        setValue(symbol);
      }}
    />
  );
}

describe("SymbolSelect", () => {
  beforeEach(() => {
    onChange.mockReset();
    vi.mocked(plutusApi.getAllSymbols).mockResolvedValue({
      items: [
        { id: "s1", name: "Iron ore" },
        { id: "s2", name: "Iron bar" },
      ] as Symbol[],
      totalCount: 2,
      skip: 0,
      take: 10,
    });
  });

  it("WhenTheFieldIsFocusedAgain_ShouldKeepTheChosenSymbol", async () => {
    // Arrange
    render(<Field initial={{ id: "s1", name: "Iron ore" }} />);
    const input = screen.getByRole("combobox");

    // Act
    fireEvent.focus(input);
    await screen.findByRole("option", { name: "Iron bar" });
    fireEvent.blur(input);

    // Assert
    expect(onChange).not.toHaveBeenCalled();
    expect(input).toHaveValue("Iron ore");
  });

  it("WhenAnotherNameIsTyped_ShouldClearTheChosenSymbol", () => {
    // Arrange
    render(<Field initial={{ id: "s1", name: "Iron ore" }} />);
    const input = screen.getByRole("combobox");
    fireEvent.focus(input);

    // Act
    fireEvent.change(input, { target: { value: "Iron b" } });

    // Assert
    expect(onChange).toHaveBeenCalledWith(null);
    expect(input).toHaveValue("Iron b");
  });

  it("WhenOnlyTheKeyboardIsUsed_ShouldSelectTheHighlightedResult", async () => {
    // Arrange
    render(<Field />);
    const input = screen.getByRole("combobox");
    fireEvent.focus(input);
    await screen.findByRole("option", { name: "Iron ore" });

    // Act
    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "Enter" });

    // Assert
    expect(onChange).toHaveBeenCalledWith({ id: "s2", name: "Iron bar" });
    expect(input).toHaveValue("Iron bar");
    expect(screen.queryByRole("option")).not.toBeInTheDocument();
  });
});
