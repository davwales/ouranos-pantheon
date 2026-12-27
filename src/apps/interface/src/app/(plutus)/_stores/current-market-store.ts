import { create } from "zustand";
import { persist } from "zustand/middleware";

export type CurrentMarketState = {
  marketId: string | null;
  setMarketId: (marketId: string) => void;
};

/**
 * The market the Plutus menu links to: the open one, or the last one opened in this browser. Kept
 * out of the Plutus store so the menu, which is on every page, doesn't load the table code.
 */
export const useCurrentMarketStore = create<CurrentMarketState>()(
  persist(
    (set) => ({
      marketId: null,
      setMarketId: (marketId) => set({ marketId }),
    }),
    { name: "plutus-current-market" },
  ),
);
