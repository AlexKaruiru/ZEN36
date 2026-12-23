"use client";

import { Check, Minus } from "lucide-react";
import { Checkbox as RadixCheckbox, Switch as RadixSwitch } from "radix-ui";
import { type ComponentProps, type ReactNode, useId } from "react";
import { cn } from "@/lib/cn";

function Labelled({
  id,
  label,
  className,
  children,
}: {
  id: string;
  label: ReactNode;
  className?: string;
  children: ReactNode;
}) {
  return (
    <div className={cn("flex items-center gap-2.5 pointer-coarse:min-h-11", className)}>
      {children}
      <label htmlFor={id} className="cursor-pointer text-sm">
        {label}
      </label>
    </div>
  );
}

export function Checkbox({
  label,
  className,
  ...props
}: ComponentProps<typeof RadixCheckbox.Root> & { label: ReactNode }) {
  const id = useId();
  return (
    <Labelled id={id} label={label} className={className}>
      <RadixCheckbox.Root
        id={id}
        className="group flex size-5 shrink-0 items-center justify-center rounded border border-line-strong bg-surface text-on-primary disabled:opacity-50 data-[state=checked]:border-primary data-[state=indeterminate]:border-primary data-[state=checked]:bg-primary data-[state=indeterminate]:bg-primary"
        {...props}
      >
        <RadixCheckbox.Indicator>
          <Check className="size-3.5 group-data-[state=indeterminate]:hidden" strokeWidth={3} aria-hidden />
          <Minus
            className="hidden size-3.5 group-data-[state=indeterminate]:block"
            strokeWidth={3}
            aria-hidden
          />
        </RadixCheckbox.Indicator>
      </RadixCheckbox.Root>
    </Labelled>
  );
}

export function Switch({
  label,
  className,
  ...props
}: ComponentProps<typeof RadixSwitch.Root> & { label: ReactNode }) {
  const id = useId();
  return (
    <Labelled id={id} label={label} className={className}>
      <RadixSwitch.Root
        id={id}
        className="h-6 w-10 shrink-0 rounded-full bg-line-strong p-0.5 transition-colors disabled:opacity-50 data-[state=checked]:bg-primary"
        {...props}
      >
        <RadixSwitch.Thumb className="block size-5 rounded-full bg-surface shadow transition-transform data-[state=checked]:translate-x-4" />
      </RadixSwitch.Root>
    </Labelled>
  );
}
