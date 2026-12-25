"use client";

import { Command } from "cmdk";
import { Check, ChevronDown, Search } from "lucide-react";
import { Popover } from "radix-ui";
import { useRef, useState } from "react";
import { cn } from "@/lib/cn";
import { finds } from "@/lib/finds";
import { msg } from "@/lib/i18n/msg";
import { control, useFieldControl } from "./field";

export interface Option {
  value: string;
  label: string;
  /** Smaller, on the right: a code, a currency. Searched too. */
  hint?: string;
}

interface ComboboxProps {
  options: Option[];
  /** "" for none. */
  value: string;
  onChange: (value: string) => void;
  /** Text while nothing is chosen; choosing it again clears (unless the field is required). */
  placeholder: string;
  /** Only without a <Field> around it. */
  "aria-label"?: string;
  disabled?: boolean;
  className?: string;
  /** For lists the server searches (thousands of patients): told what is typed; `options` are then its answer. */
  onSearch?: (typed: string) => void;
}

/** Pick one from a list too long for a <Select>: type part of the name or code. Shows the first 100 that match. */
export function Combobox({
  options,
  value,
  onChange,
  placeholder,
  disabled,
  className,
  onSearch,
  ...props
}: ComboboxProps) {
  const { required, ...field } = useFieldControl() ?? {};
  const [open, setOpen] = useState(false);
  const [typed, setTyped] = useState("");
  const form = useRef<HTMLInputElement>(null);
  const [picked, setPicked] = useState<Option>(); // may be missing from the server's next answer
  const chosen = options.find((o) => o.value === value) ?? (picked?.value === value ? picked : undefined);
  const type = (next: string) => {
    setTyped(next);
    onSearch?.(next.trim());
  };

  const textOf = (o: Option) => `${o.label} ${o.hint ?? ""}`;
  const found =
    typed && !onSearch
      ? options
          .map((o) => ({ o, score: finds(textOf(o), typed) }))
          .filter((x) => x.score > 0)
          .sort((a, b) => b.score - a.score)
          .map((x) => x.o)
      : options;

  const choose = (next: string) => {
    setOpen(false);
    if (next === value) return;
    setPicked(options.find((o) => o.value === next));
    onChange(next);
    form.current?.dispatchEvent(new Event("input", { bubbles: true })); // the tab learns that its form has changed
  };

  return (
    <Popover.Root
      modal // or its list does not scroll with the wheel inside a dialog
      open={open}
      onOpenChange={(next) => {
        setOpen(next);
        type("");
      }}
    >
      <div className={cn("relative min-w-0", className)}>
        {/* The browser's own "fill in this field" message needs a real input. */}
        <input
          ref={form}
          tabIndex={-1}
          aria-hidden
          required={required}
          value={value}
          onChange={() => {}}
          className="pointer-events-none absolute inset-0 -z-10 size-full opacity-0"
        />
        <Popover.Trigger asChild>
          <button
            type="button"
            role="combobox"
            aria-expanded={open}
            aria-required={required}
            disabled={disabled}
            {...field}
            {...props}
            className={cn(control, "flex h-9 items-center gap-2 text-left pointer-coarse:h-11")}
          >
            <span className={cn("flex-1 truncate", !chosen && "text-muted")}>
              {chosen?.label ?? placeholder}
            </span>
            <ChevronDown className="size-4 shrink-0 text-muted" aria-hidden />
          </button>
        </Popover.Trigger>
      </div>
      <Popover.Portal>
        <Popover.Content
          align="start"
          sideOffset={4}
          collisionPadding={8}
          className="data-[state=closed]:fade-out-0 data-[state=open]:fade-in-0 z-50 w-(--radix-popover-trigger-width) min-w-72 max-w-[calc(100vw-1rem)] rounded-lg border border-line bg-raised text-ink shadow-lg data-[state=closed]:animate-out data-[state=open]:animate-in"
        >
          <Command shouldFilter={false} label={placeholder}>
            <div className="flex items-center gap-2 border-line border-b px-3">
              <Search className="size-4 shrink-0 text-muted" aria-hidden />
              <Command.Input
                autoFocus
                value={typed}
                onValueChange={type}
                placeholder={msg("common.search")}
                className="h-10 w-full bg-transparent text-base outline-none placeholder:text-muted sm:text-sm"
              />
            </div>
            <Command.List className="max-h-64 overflow-y-auto p-1">
              <Command.Empty className="px-3 py-6 text-center text-muted text-sm">
                {msg("table.noMatch", { search: typed })}
              </Command.Empty>
              {!required && value && !typed && (
                <Item value="" label={placeholder} onSelect={() => choose("")} className="text-muted" />
              )}
              {found.slice(0, 100).map((o) => (
                <Item key={o.value} {...o} chosen={o.value === value} onSelect={() => choose(o.value)} />
              ))}
            </Command.List>
          </Command>
        </Popover.Content>
      </Popover.Portal>
    </Popover.Root>
  );
}

function Item({
  value,
  label,
  hint,
  chosen,
  onSelect,
  className,
}: Option & { chosen?: boolean; onSelect: () => void; className?: string }) {
  return (
    <Command.Item
      value={value || "none"}
      onSelect={onSelect}
      className={cn(
        "flex cursor-pointer items-center gap-2 rounded px-2.5 py-1.5 text-sm data-[selected=true]:bg-primary-soft data-[selected=true]:text-on-primary-soft pointer-coarse:py-2.5",
        className,
      )}
    >
      <span className="min-w-0 flex-1 truncate">{label}</span>
      {hint && <span className="shrink-0 text-muted text-xs">{hint}</span>}
      {chosen && <Check className="size-4 shrink-0" aria-hidden />}
    </Command.Item>
  );
}
