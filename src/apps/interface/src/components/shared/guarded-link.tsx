"use client";

import { confirmLeave } from "@/hooks/use-unsaved-changes-guard";
import Link from "next/link";
import { type ComponentProps } from "react";

/** A link that asks first when an open editor has unsaved changes. */
export function GuardedLink(props: Omit<ComponentProps<typeof Link>, "onNavigate">) {
  return (
    <Link
      {...props}
      onNavigate={(event) => {
        if (!confirmLeave()) {
          event.preventDefault();
        }
      }}
    />
  );
}
