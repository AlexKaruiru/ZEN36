"use client";

import { msg } from "@/lib/i18n/msg";
import { Input } from "./field";

export interface DateRangeValue {
  /** "2026-12-23", or "" for no limit. Both days count. */
  from: string;
  to: string;
}

/** From and to, for filters above a list or a report. */
export function DateRange({
  value,
  onChange,
}: {
  value: DateRangeValue;
  onChange: (value: DateRangeValue) => void;
}) {
  return (
    <div className="flex items-center gap-2 max-sm:w-full">
      <Input
        type="date"
        aria-label={msg("common.from")}
        value={value.from}
        max={value.to || undefined}
        onChange={(e) => onChange({ ...value, from: e.target.value })}
      />
      <span className="text-muted text-sm" aria-hidden>
        {msg("common.to").toLowerCase()}
      </span>
      <Input
        type="date"
        aria-label={msg("common.to")}
        value={value.to}
        min={value.from || undefined}
        onChange={(e) => onChange({ ...value, to: e.target.value })}
      />
    </div>
  );
}
