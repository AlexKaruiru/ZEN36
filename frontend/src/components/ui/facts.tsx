import type { ReactNode } from "react";
import { cn } from "@/lib/cn";

export interface Fact {
  label: string;
  /** Left out when null or undefined. */
  value: ReactNode;
  /** Takes the full width: a description, say. */
  wide?: boolean;
}

/** The details of one record as label and value, for the top of its page. */
export function Facts({ items }: { items: Fact[] }) {
  return (
    <dl className="grid grid-cols-2 gap-x-6 gap-y-4 text-sm lg:grid-cols-4">
      {items
        .filter((f) => f.value !== null && f.value !== undefined && f.value !== false && f.value !== "")
        .map((f) => (
          <div key={f.label} className={cn("min-w-0", f.wide && "col-span-full")}>
            <dt className="text-muted">{f.label}</dt>
            <dd className="mt-0.5 break-words font-medium">{f.value}</dd>
          </div>
        ))}
    </dl>
  );
}
