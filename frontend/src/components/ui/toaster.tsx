"use client";

import { Toaster as Sonner } from "sonner";
import { useAppearance } from "@/components/appearance-provider";
import { msg } from "@/lib/i18n/msg";

export { toast } from "sonner";

/** Short messages after an action: toast.success(msg(...)). Mounted once in the root layout. */
export function Toaster() {
  const { mode } = useAppearance();
  return (
    <Sonner
      theme={mode}
      position="bottom-right"
      closeButton
      containerAriaLabel={msg("toast.region")}
      style={
        {
          "--normal-bg": "var(--raised)",
          "--normal-text": "var(--ink)",
          "--normal-border": "var(--line)",
          "--font-family": "inherit",
        } as React.CSSProperties
      }
    />
  );
}
