import { type NavigationBarItem } from "@/components/shared/responsive-navigation-bar/types";

export const HESTIA_NAVIGATION: NavigationBarItem = {
  label: "Hestia",
  options: [
    {
      label: "Recipes",
      description: "Browse your saved recipes.",
      href: "/hestia/recipes",
    },
    {
      label: "Shopping List",
      description: "Build a grocery list from saved recipes.",
      href: "/hestia/shopping-list",
    },
  ],
};
