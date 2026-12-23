import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { DataTableSorting } from "./data-table-sorting";
import { type ExtendedColumnDef } from "./types";

const total: ExtendedColumnDef<Record<string, unknown>> = { id: "total", header: "Total" };
const actions: ExtendedColumnDef<Record<string, unknown>> = {
  id: "actions",
  header: "",
  disableSorting: true,
};

describe("DataTableSorting", () => {
  it("sorts by a column when its arrow is clicked", () => {
    const onSortChange = vi.fn();
    const { container } = render(<DataTableSorting columns={[total]} onSortChange={onSortChange} />);

    fireEvent.click(container.querySelector("svg")!);

    expect(onSortChange).toHaveBeenCalledWith({ total: "ASC" });
  });

  it("offers no sorting for a column that disables it", () => {
    const { container } = render(<DataTableSorting columns={[actions]} onSortChange={vi.fn()} />);

    expect(container.querySelector("svg")).toBeNull();
    expect(screen.queryByRole("button")).toBeNull();
  });
});
