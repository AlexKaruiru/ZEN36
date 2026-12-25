"use client";

import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { Select } from "./field";

/** This year and the five before it. */
export function YearSelect({
  value,
  onChange,
  ahead,
}: {
  value: number;
  onChange: (year: number) => void;
  /** Next year too, for what is planned ahead. */
  ahead?: boolean;
}) {
  const now = Number(today().slice(0, 4));
  return (
    <Select aria-label={msg("month.year")} value={value} onChange={(e) => onChange(Number(e.target.value))}>
      {(ahead ? [-1, 0, 1, 2, 3, 4, 5] : [0, 1, 2, 3, 4, 5]).map((ago) => (
        <option key={ago}>{now - ago}</option>
      ))}
    </Select>
  );
}
