import SidebarLink from "@/components/shared/responsive-navigation-bar/sidebar-link";
import { SidebarProvider } from "@/components/ui/sidebar";
import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

describe("SidebarLink", () => {
  it("WhenRendered_ShouldMakeTheWholeRowTheLink", () => {
    // Act
    render(
      <SidebarProvider>
        <SidebarLink label="Explorer" href="/plutus/m1/explorer" />
      </SidebarProvider>,
    );

    // Assert
    const link = screen.getByRole("link", { name: "Explorer" });
    expect(link).toHaveAttribute("href", "/plutus/m1/explorer");
    expect(link).toHaveAttribute("data-slot", "sidebar-menu-button");
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });
});
