import { type ReactNode } from "react";
import { create } from "zustand";

type BreadcrumbState = {
  labels: Record<string, string>;
  setLabel: (segment: string, label: string) => void;
  /** Controls shown in place of a segment's link, e.g. to switch to a sibling. */
  switchers: Record<string, ReactNode>;
  setSwitcher: (segment: string, switcher: ReactNode) => void;
  clearSwitcher: (segment: string) => void;
};

export const useBreadcrumbStore = create<BreadcrumbState>((set) => ({
  labels: {},
  setLabel: (segment, label) =>
    set((state) => ({ labels: { ...state.labels, [segment]: label } })),
  switchers: {},
  setSwitcher: (segment, switcher) =>
    set((state) => ({ switchers: { ...state.switchers, [segment]: switcher } })),
  clearSwitcher: (segment) =>
    set((state) => {
      const { [segment]: _removed, ...switchers } = state.switchers;
      return { switchers };
    }),
}));
