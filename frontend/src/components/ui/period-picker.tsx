"use client";

import { msg } from "@/lib/i18n/msg";
import { type RangePreset, rangeOf } from "@/lib/ranges";
import { DateRange, type DateRangeValue } from "./date-range";
import { Select } from "./field";

/** The period of a report: by name ("Last month") or from any day to any day. */
export function PeriodPicker({
  value,
  onChange,
  presets = ["thisMonth", "lastMonth", "thisYear", "lastYear"],
}: {
  value: DateRangeValue;
  onChange: (value: DateRangeValue) => void;
  presets?: RangePreset[];
}) {
  const named = presets.find((p) => {
    const range = rangeOf(p);
    return range.from === value.from && range.to === value.to;
  });
  return (
    <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
      <Select
        aria-label={msg("ledger.col.period")}
        value={named ?? ""}
        onChange={(e) => onChange(rangeOf(e.target.value as RangePreset))}
      >
        {!named && <option value="">{msg("range.other")}</option>}
        {presets.map((p) => (
          <option key={p} value={p}>
            {msg(`range.${p}`)}
          </option>
        ))}
      </Select>
      <DateRange value={value} onChange={onChange} />
    </div>
  );
}
