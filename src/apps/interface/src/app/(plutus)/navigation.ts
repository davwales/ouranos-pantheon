"use client";

import { type NavigationBarItem } from "@/components/shared/responsive-navigation-bar/types";
import { useCurrentMarketStore } from "@/app/(plutus)/_stores/current-market-store";

export type MarketFeature = {
  name: string;
  description: string;
  segment: string;
};

export const MARKET_FEATURES: MarketFeature[] = [
  {
    name: "Explorer",
    description:
      "Explore market data and gain insights into pricing trends to make informed investment decisions.",
    segment: "explorer",
  },
  {
    name: "Recipes",
    description:
      "Discover how you can combine different symbols to exploit a margin.",
    segment: "recipes",
  },
  {
    name: "Forecasts",
    description: "Get a glimpse of the future with our AI-powered forecasts.",
    segment: "forecasts",
  },
  {
    name: "Recent Trades",
    description:
      "View trades as they come in, gaining insights into the market before anyone else.",
    segment: "recent",
  },
  {
    name: "Signal Rankings",
    description:
      "See which symbols have the strongest signals across all investment intents.",
    segment: "signals",
  },
  {
    name: "Groups",
    description:
      "Organize symbols into custom groups like wishlists or categories to browse related items together.",
    segment: "groups",
  },
  {
    name: "Strategies",
    description:
      "Define and manage trading strategies. Configure parameters, toggle active status, and review past performance.",
    segment: "strategies",
  },
  {
    name: "Portfolio",
    description:
      "Track and manage your positions. Create, edit, close, and link buy and sell positions.",
    segment: "portfolio",
  },
];

export function marketHref(marketId: string, segment?: string): string {
  return segment ? `/plutus/${marketId}/${segment}` : `/plutus/${marketId}`;
}

/** Links to a view before any market is known; `/plutus` picks the market and opens the view. */
function unknownMarketHref(segment?: string): string {
  return segment ? `/plutus?view=${segment}` : "/plutus";
}

export function findMarketFeature(segment: unknown): MarketFeature | undefined {
  return MARKET_FEATURES.find((feature) => feature.segment === segment);
}

/**
 * The same view in another market. An entity belongs to one market, so its detail page leads to the
 * list it is in, or to the Overview when it has none.
 */
export function switchMarketHref(pathname: string, marketId: string): string {
  const [, , , segment] = pathname.split("/");
  return marketHref(marketId, findMarketFeature(segment)?.segment);
}

export function usePlutusNavigation(): NavigationBarItem {
  const marketId = useCurrentMarketStore((state) => state.marketId);
  const hrefOf = (segment?: string) =>
    marketId ? marketHref(marketId, segment) : unknownMarketHref(segment);

  return {
    label: "Plutus",
    options: [
      {
        label: "Overview",
        description: "See how the whole market is trending and when it is most active.",
        href: hrefOf(),
      },
      ...MARKET_FEATURES.map(({ name, description, segment }) => ({
        label: name,
        description,
        href: hrefOf(segment),
      })),
    ],
  };
}
