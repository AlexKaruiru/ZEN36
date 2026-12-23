"use client";

import { ChevronDown, Eye, EyeOff } from "lucide-react";
import { type ComponentProps, createContext, type ReactNode, useContext, useId, useState } from "react";
import { cn } from "@/lib/cn";
import { msg } from "@/lib/i18n/msg";

const FieldContext = createContext<{
  id: string;
  describedBy?: string;
  invalid: boolean;
  required?: boolean;
} | null>(null);

interface FieldProps {
  label: ReactNode;
  hint?: ReactNode;
  error?: ReactNode;
  required?: boolean;
  /** Keeps the label for screen readers only (e.g. inside a table row). */
  hideLabel?: boolean;
  className?: string;
  children: ReactNode;
}

/** Label, control, hint and error. The control inside picks up the id, error state and descriptions by itself. */
export function Field({ label, hint, error, required, hideLabel, className, children }: FieldProps) {
  const id = useId();
  const note = error ?? hint;
  return (
    <FieldContext
      value={{ id, describedBy: note ? `${id}-note` : undefined, invalid: Boolean(error), required }}
    >
      <div className={cn("min-w-0 space-y-1.5", className)}>
        <label htmlFor={id} className={hideLabel ? "sr-only" : "block font-medium text-sm"}>
          {label}
          {required && (
            <span className="ml-0.5 text-danger" aria-hidden>
              *
            </span>
          )}
        </label>
        {children}
        {note && (
          <p id={`${id}-note`} className={cn("text-xs", error ? "text-danger" : "text-muted")}>
            {note}
          </p>
        )}
      </div>
    </FieldContext>
  );
}

/** What Field gives its control. Anything set on the control itself wins. */
export function useFieldControl() {
  const field = useContext(FieldContext);
  if (!field) return {};
  return {
    id: field.id,
    required: field.required,
    "aria-describedby": field.describedBy,
    "aria-invalid": field.invalid || undefined,
  };
}

/** 16 px text on phones: smaller makes iOS zoom into the field. */
export const control =
  "w-full min-w-0 rounded-md border border-line-strong bg-surface px-3 text-base text-ink transition-colors placeholder:text-muted focus-visible:border-primary focus-visible:outline-offset-0 disabled:cursor-not-allowed disabled:bg-subtle disabled:text-muted aria-invalid:border-danger sm:text-sm";

export function Input({ className, ...props }: ComponentProps<"input">) {
  return (
    <input {...useFieldControl()} className={cn(control, "h-9 pointer-coarse:h-11", className)} {...props} />
  );
}

/** An amount: right-aligned, equal-width digits, number keypad on phones. Read it with parseAmount ("1,250.50"). */
export function AmountInput({ className, ...props }: ComponentProps<"input">) {
  return (
    <Input
      inputMode="decimal"
      pattern="[0-9, ]*[.]?[0-9]*"
      title={msg("field.amount")}
      autoComplete="off"
      className={cn("text-right tabular-nums", className)}
      {...props}
    />
  );
}

/** A password, with a button to see what was typed. */
export function PasswordInput({ className, ...props }: ComponentProps<"input">) {
  const [shown, setShown] = useState(false);
  const Icon = shown ? EyeOff : Eye;
  return (
    <div className="relative">
      <Input {...props} type={shown ? "text" : "password"} className={cn("pr-11", className)} />
      <button
        type="button"
        aria-pressed={shown}
        aria-label={msg("password.show")}
        onClick={() => setShown(!shown)}
        className="absolute inset-y-0 right-0 flex w-10 items-center justify-center text-muted hover:text-ink"
      >
        <Icon className="size-4" aria-hidden />
      </button>
    </div>
  );
}

export function Textarea({ className, ...props }: ComponentProps<"textarea">) {
  return <textarea rows={3} {...useFieldControl()} className={cn(control, "py-2", className)} {...props} />;
}

/** The browser's own select: phones show their native picker. */
export function Select({ className, children, ...props }: ComponentProps<"select">) {
  return (
    <div className="relative min-w-0">
      <select
        {...useFieldControl()}
        className={cn(control, "h-9 appearance-none truncate pr-9 pointer-coarse:h-11", className)}
        {...props}
      >
        {children}
      </select>
      <ChevronDown
        className="pointer-events-none absolute top-1/2 right-3 size-4 -translate-y-1/2 text-muted"
        aria-hidden
      />
    </div>
  );
}
