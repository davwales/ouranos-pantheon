"use client";

import { GuardedLink } from "@/components/shared/guarded-link";
import { Typography } from "@/components/shared/typography";
import { SidebarMenuButton, useSidebar } from "@/components/ui/sidebar";
import { cn } from "@/lib/utils";
import React from "react";

export default function SidebarLink({
    label,
    href,
    className,
    ...props
}: Omit<React.ComponentProps<typeof SidebarMenuButton>, "asChild"> & {
    label: string;
    href: string;
}) {
    const { toggleSidebar } = useSidebar();

    return (
        <SidebarMenuButton {...props} asChild onClick={toggleSidebar} className={cn("py-5", className)}>
            <GuardedLink href={href}>
                <Typography variant="h4">{label}</Typography>
            </GuardedLink>
        </SidebarMenuButton>
    );
}
