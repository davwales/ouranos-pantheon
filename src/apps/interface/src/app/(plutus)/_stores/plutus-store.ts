import {
  type DataTableState,
  EMPTY_FILTER,
} from "@/components/shared/responsive-data-table";
import { TimeFrameKey } from "@/app/(plutus)/_constants/time-frames";
import { create } from "zustand";

export type PlutusState = {
  timeFrameKey: TimeFrameKey;
  setTimeFrameKey: (key: TimeFrameKey) => void;
  explorerTableState: DataTableState;
  setExplorerTableState: (state: DataTableState) => void;
  recipesTableState: DataTableState;
  setRecipesTableState: (state: DataTableState) => void;
  forecastsTableState: DataTableState;
  setForecastsTableState: (state: DataTableState) => void;
  recentTradesTableState: DataTableState;
  setRecentTradesTableState: (state: DataTableState) => void;
  signalRankingsTableState: DataTableState;
  setSignalRankingsTableState: (state: DataTableState) => void;
  symbolGroupsTableState: DataTableState;
  setSymbolGroupsTableState: (state: DataTableState) => void;
  strategiesTableState: DataTableState;
  setStrategiesTableState: (state: DataTableState) => void;
  backtestsTableState: DataTableState;
  /** The strategy whose backtests were paged through; another one starts on its first page. */
  backtestsStrategyId: string | null;
  setBacktestsTableState: (strategyId: string, state: DataTableState) => void;
  openPositionsTableState: DataTableState;
  setOpenPositionsTableState: (state: DataTableState) => void;
  closedPositionsTableState: DataTableState;
  setClosedPositionsTableState: (state: DataTableState) => void;
  /** The tables are shared by every market, and a page number means nothing in another one. */
  resetPagination: () => void;
};

export function toFirstPage(state: DataTableState): DataTableState {
  return { ...state, pagination: { ...state.pagination, skip: 0 } };
}

export const usePlutusStore = create<PlutusState>((set) => ({
  timeFrameKey: "OneHour",
  setTimeFrameKey: (key) => set({ timeFrameKey: key }),
  explorerTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { totalGain: "DESC" },
  },
  setExplorerTableState: (state) => set({ explorerTableState: state }),
  recipesTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { averageMargin: "DESC" },
  },
  setRecipesTableState: (state) => set({ recipesTableState: state }),
  forecastsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { pathReturn: "DESC" },
  },
  setForecastsTableState: (state) => set({ forecastsTableState: state }),
  recentTradesTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: {},
  },
  setRecentTradesTableState: (state) => set({ recentTradesTableState: state }),
  signalRankingsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: {
      logic: "and",
      items: [{ field: "signalCount", operator: "gt", value: 1 }],
    },
    sort: { overallScore: "DESC" },
  },
  setSignalRankingsTableState: (state) =>
    set({ signalRankingsTableState: state }),
  symbolGroupsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { name: "ASC" },
  },
  setSymbolGroupsTableState: (state) => set({ symbolGroupsTableState: state }),
  strategiesTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { createdAt: "DESC" },
  },
  setStrategiesTableState: (state) => set({ strategiesTableState: state }),
  backtestsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { createdAt: "DESC" },
  },
  backtestsStrategyId: null,
  setBacktestsTableState: (strategyId, state) =>
    set({ backtestsStrategyId: strategyId, backtestsTableState: state }),
  openPositionsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { createdAt: "DESC" },
  },
  setOpenPositionsTableState: (state) =>
    set({ openPositionsTableState: state }),
  closedPositionsTableState: {
    pagination: { pageSize: 10, skip: 0, take: 10 },
    filter: EMPTY_FILTER,
    sort: { createdAt: "DESC" },
  },
  setClosedPositionsTableState: (state) =>
    set({ closedPositionsTableState: state }),
  resetPagination: () =>
    set((state) => ({
      explorerTableState: toFirstPage(state.explorerTableState),
      recipesTableState: toFirstPage(state.recipesTableState),
      forecastsTableState: toFirstPage(state.forecastsTableState),
      recentTradesTableState: toFirstPage(state.recentTradesTableState),
      signalRankingsTableState: toFirstPage(state.signalRankingsTableState),
      symbolGroupsTableState: toFirstPage(state.symbolGroupsTableState),
      strategiesTableState: toFirstPage(state.strategiesTableState),
      backtestsTableState: toFirstPage(state.backtestsTableState),
      openPositionsTableState: toFirstPage(state.openPositionsTableState),
      closedPositionsTableState: toFirstPage(state.closedPositionsTableState),
    })),
}));
