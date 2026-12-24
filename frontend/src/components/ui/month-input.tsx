"use client";

import { useState } from "react";
import { msg } from "@/lib/i18n/msg";
import { Input, Select } from "./field";

const monthName = new Intl.DateTimeFormat("en-KE", { month: "long", timeZone: "UTC" });
const months = Array.from({ length: 12 }, (_, i) => ({
  value: String(i + 1).padStart(2, "0"),
  name: monthName.format(new Date(Date.UTC(2026, i, 1))),
}));
const parts = (value: string) => ({ value, month: value.slice(5, 7), year: value.slice(0, 4) });

/**
 * A month and a year, as the first of that month: "2026-12-01"; "" while it is not complete. The browser's own month field
 * is missing in Firefox and Safari.
 */
export function MonthInput({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const [shown, setShown] = useState(() => parts(value));
  if (shown.value !== value) setShown(parts(value)); // set from outside
  const change = (month: string, year: string) => {
    const next = month && /^[12]\d{3}$/.test(year) ? `${year}-${month}-01` : "";
    setShown({ value: next, month, year });
    if (next !== value) onChange(next);
  };
  return (
    <div className="flex gap-2">
      <div className="min-w-0 grow">
        <Select value={shown.month} onChange={(e) => change(e.target.value, shown.year)}>
          <option value="">{msg("month.pick")}</option>
          {months.map((m) => (
            <option key={m.value} value={m.value}>
              {m.name}
            </option>
          ))}
        </Select>
      </div>
      <div className="w-20 shrink-0">
        <Input
          id={undefined}
          aria-label={msg("month.year")}
          inputMode="numeric"
          pattern="[12][0-9]{3}"
          maxLength={4}
          placeholder={msg("month.year")}
          required={shown.month !== ""}
          value={shown.year}
          onChange={(e) => change(shown.month, e.target.value)}
        />
      </div>
    </div>
  );
}
