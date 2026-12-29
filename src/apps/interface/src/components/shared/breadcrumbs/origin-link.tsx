"use client";

import { GuardedLink } from "@/components/shared/guarded-link";
import { usePathname } from "next/navigation";
import { type ComponentProps } from "react";
import { ORIGIN_PARAM } from "./breadcrumb-trail";

type OriginLinkProps = Omit<ComponentProps<typeof GuardedLink>, "href"> & { href: string };

export function OriginLink({ href, ...props }: OriginLinkProps) {
  const pathname = usePathname();
  const params = new URLSearchParams({ [ORIGIN_PARAM]: pathname });
  return <GuardedLink href={`${href}?${params}`} {...props} />;
}
