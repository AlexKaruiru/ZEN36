"use client";

import { Construction } from "lucide-react";
import { EmptyState } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { msg } from "@/lib/i18n/msg";
import { matchScreen } from "@/lib/screens";

/** Stands in for every screen in lib/planned-screens.ts. */
export default function PlannedScreen() {
  const title = matchScreen(useScreenTab().path)?.screen.title;
  return (
    <EmptyState
      icon={<Construction aria-hidden />}
      title={msg("planned.title")}
      description={title && msg("planned.body", { title: msg(title) })}
    />
  );
}
