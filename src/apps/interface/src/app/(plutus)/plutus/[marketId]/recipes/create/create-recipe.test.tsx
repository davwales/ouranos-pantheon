import CreateRecipePage from "@/app/(plutus)/plutus/[marketId]/recipes/create/page";
import { type Symbol, plutusApi } from "@/app/(plutus)/_api/plutus";
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("next/navigation", () => ({
  useParams: () => ({ marketId: "market-1" }),
  usePathname: () => "/plutus/market-1/recipes/create",
  useRouter: () => ({ replace: vi.fn() }),
}));

vi.mock("@/app/(plutus)/_api/plutus", () => ({
  plutusApi: { getAllSymbols: vi.fn() },
}));

describe("CreateRecipePage", () => {
  beforeEach(() => {
    vi.mocked(plutusApi.getAllSymbols).mockResolvedValue({
      items: [{ id: "s1", name: "Iron ore" }] as Symbol[],
      totalCount: 1,
      skip: 0,
      take: 10,
    });
  });

  it("WhenAddInputIsCancelled_ShouldNotOfferItsSymbolAsAnOutput", async () => {
    // Arrange
    render(<CreateRecipePage />);
    fireEvent.click(screen.getByRole("button", { name: "Add Input" }));
    fireEvent.click(await screen.findByText("Iron ore"));
    expect(screen.getByRole("button", { name: "Add (1)" })).toBeEnabled();

    // Act
    fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    fireEvent.click(screen.getByRole("button", { name: "Add Output" }));

    // Assert
    expect(await screen.findByRole("button", { name: "Add" })).toBeDisabled();
  });
});
