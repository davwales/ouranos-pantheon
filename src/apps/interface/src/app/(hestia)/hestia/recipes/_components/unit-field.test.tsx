import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import { describe, expect, it } from "vitest";
import { UnitField } from "./unit-field";

function ControlledUnitField({ initialValue }: { initialValue: string }) {
  const [value, setValue] = useState(initialValue);
  return <UnitField value={value} onChange={setValue} ariaLabel="Unit" />;
}

async function chooseOption(name: RegExp) {
  fireEvent.click(screen.getByRole("combobox", { name: "Unit" }));
  fireEvent.click(await screen.findByRole("option", { name }));
}

describe("UnitField", () => {
  it("keeps the text box while typing a custom unit that starts with a listed one", async () => {
    render(<ControlledUnitField initialValue="" />);
    await chooseOption(/^other…$/i);

    for (const typed of ["l", "la", "large"]) {
      fireEvent.change(screen.getByRole("textbox", { name: "Unit" }), {
        target: { value: typed },
      });
    }

    expect(screen.getByRole("textbox", { name: "Unit" })).toHaveValue("large");
  });

  it("shows a listed unit in the dropdown", () => {
    render(<ControlledUnitField initialValue="cup" />);

    expect(screen.getByRole("combobox", { name: "Unit" })).toHaveTextContent("cup");
  });

  it("returns to the dropdown from a custom unit", async () => {
    render(<ControlledUnitField initialValue="large" />);

    fireEvent.click(screen.getByRole("button", { name: "Unit - use list" }));
    await chooseOption(/^g$/);

    expect(screen.getByRole("combobox", { name: "Unit" })).toHaveTextContent("g");
  });
});
