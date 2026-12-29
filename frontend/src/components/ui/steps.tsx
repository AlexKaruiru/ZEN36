"use client";

import { Check } from "lucide-react";
import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";

export interface Step {
  id: string;
  label: string;
  /** Nothing is missing there. */
  done?: boolean;
  content: ReactNode;
}

interface StepsProps {
  steps: Step[];
  /** The id of the one shown. */
  current: string;
  onChange: (id: string) => void;
}

/** A long form in parts, gone through in order or by a click on any part. On a phone the list is one line. */
export function Steps({ steps, current, onChange }: StepsProps) {
  const index = Math.max(
    0,
    steps.findIndex((s) => s.id === current),
  );
  return (
    <div className="grid gap-5 lg:grid-cols-[14rem_1fr]">
      <nav aria-label={msg("steps.label")} className="min-w-0">
        <p className="mb-2 text-muted text-sm lg:hidden">
          {msg("steps.of", { number: index + 1, count: steps.length })}
        </p>
        <ol className="flex gap-1 overflow-x-auto pb-1 lg:flex-col">
          {steps.map((s, i) => (
            <li key={s.id}>
              <button
                type="button"
                aria-current={i === index ? "step" : undefined}
                onClick={() => onChange(s.id)}
                className={cn(
                  "flex w-full items-center gap-2.5 whitespace-nowrap rounded-md px-2.5 py-2 text-left text-sm hover:bg-subtle pointer-coarse:py-3",
                  i === index && "bg-subtle font-medium text-primary",
                )}
              >
                <span
                  className={cn(
                    "flex size-6 shrink-0 items-center justify-center rounded-full border border-line-strong text-xs",
                    i === index && "border-primary",
                  )}
                >
                  {s.done ? <Check className="size-3.5" aria-label={msg("steps.done")} /> : i + 1}
                </span>
                {s.label}
              </button>
            </li>
          ))}
        </ol>
      </nav>
      <div key={steps[index]?.id} className="min-w-0">
        {steps[index]?.content}
      </div>
    </div>
  );
}
