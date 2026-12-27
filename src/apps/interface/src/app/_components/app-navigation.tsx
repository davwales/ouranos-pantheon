"use client";

import { CommandPalette } from "@/app/_components/command-palette";
import { navigationItems } from "@/app/_components/navigation-items";
import { usePlutusNavigation } from "@/app/(plutus)/navigation";
import ResponsiveNavigationBar from "@/components/shared/responsive-navigation-bar/responsive-navigation-bar";
import { ThemeToggle } from "@/components/shared/theme-toggle";

export function AppNavigation() {
  const plutusNavigation = usePlutusNavigation();

  return (
    <ResponsiveNavigationBar
      items={navigationItems(plutusNavigation)}
      utilities={
        <>
          <CommandPalette />
          <ThemeToggle />
        </>
      }
    />
  );
}
