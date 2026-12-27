import { usePlutusStore } from "@/app/(plutus)/_stores/plutus-store";
import { beforeEach, describe, expect, it } from "vitest";

describe("usePlutusStore", () => {
  beforeEach(() => {
    usePlutusStore.setState(usePlutusStore.getInitialState());
  });

  it("WhenPaginationReset_ShouldOnlyChangeThePage", () => {
    // Arrange
    const { explorerTableState, setExplorerTableState } = usePlutusStore.getState();
    const filtered = {
      ...explorerTableState,
      searchQuery: "roi > 5",
      pagination: { pageSize: 20, skip: 40, take: 20 },
    };
    setExplorerTableState(filtered);

    // Act
    usePlutusStore.getState().resetPagination();

    // Assert
    expect(usePlutusStore.getState().explorerTableState).toEqual({
      ...filtered,
      pagination: { pageSize: 20, skip: 0, take: 20 },
    });
  });

  it("WhenPaginationReset_ShouldCoverEveryTable", () => {
    // Arrange
    const tableKeys = Object.keys(usePlutusStore.getState()).filter((key) =>
      /^(?!set).*TableState$/.test(key),
    );
    const onPageThree = { pagination: { pageSize: 10, skip: 20, take: 10 } };
    usePlutusStore.setState(Object.fromEntries(tableKeys.map((key) => [key, onPageThree])));

    // Act
    usePlutusStore.getState().resetPagination();

    // Assert
    const state = usePlutusStore.getState() as unknown as Record<string, typeof onPageThree>;
    expect(tableKeys).not.toHaveLength(0);
    expect(tableKeys.filter((key) => state[key].pagination.skip !== 0)).toEqual([]);
  });
});
