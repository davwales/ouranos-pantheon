import { HERMES_NAVIGATION } from "@/app/(hermes)/navigation";
import { HESTIA_NAVIGATION } from "@/app/(hestia)/navigation";
import { type NavigationBarItem } from "@/components/shared/responsive-navigation-bar/types";

const HOME_NAVIGATION: NavigationBarItem = {
  label: "Home",
  options: [
    {
      label: "Home",
      description: "Dashboard across every module.",
      href: "/",
    },
  ],
};

/** The menus with fixed links. Plutus is missing because its links depend on the current market. */
export const FIXED_NAVIGATION_ITEMS: NavigationBarItem[] = [
  HOME_NAVIGATION,
  HERMES_NAVIGATION,
  HESTIA_NAVIGATION,
];

/** Every module's menu, in the order the navigation bar shows them. */
export function navigationItems(plutusNavigation: NavigationBarItem): NavigationBarItem[] {
  return [HOME_NAVIGATION, HERMES_NAVIGATION, plutusNavigation, HESTIA_NAVIGATION];
}
