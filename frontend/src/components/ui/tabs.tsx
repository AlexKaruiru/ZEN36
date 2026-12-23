"use client";

import { Tabs as Radix } from "radix-ui";
import type { ReactNode } from "react";
import { cn } from "@/lib/cn";

export interface Tab {
  id: string;
  label: ReactNode;
  content: ReactNode;
}

/** Tabs scroll sideways when they do not fit. */
export function Tabs({
  tabs,
  defaultTab,
  className,
}: {
  tabs: Tab[];
  defaultTab?: string;
  className?: string;
}) {
  return (
    <Radix.Root defaultValue={defaultTab ?? tabs[0]?.id} className={className}>
      <Radix.List className="flex gap-1 overflow-x-auto border-line border-b">
        {tabs.map((t) => (
          <Radix.Trigger
            key={t.id}
            value={t.id}
            className={cn(
              "-mb-px whitespace-nowrap border-transparent border-b-2 px-3 py-2 font-medium text-muted text-sm hover:text-ink focus-visible:-outline-offset-2 pointer-coarse:py-3",
              "data-[state=active]:border-primary data-[state=active]:text-primary",
            )}
          >
            {t.label}
          </Radix.Trigger>
        ))}
      </Radix.List>
      {tabs.map((t) => (
        <Radix.Content key={t.id} value={t.id} className="pt-4">
          {t.content}
        </Radix.Content>
      ))}
    </Radix.Root>
  );
}
