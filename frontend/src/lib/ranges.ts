import { addDays, endOfMonth, today } from "./format";

export type RangePreset = "toDate" | "thisMonth" | "lastMonth" | "thisYear" | "lastYear";

/** The first and last day of a period people ask for by name. "toDate" has no first day: everything up to today. */
export function rangeOf(preset: RangePreset, now = today()): { from: string; to: string } {
  const month = (day: string) => ({ from: `${day.slice(0, 7)}-01`, to: endOfMonth(day) });
  const year = Number(now.slice(0, 4));
  switch (preset) {
    case "toDate":
      return { from: "", to: now };
    case "thisMonth":
      return month(now);
    case "lastMonth":
      return month(addDays(`${now.slice(0, 7)}-01`, -1));
    case "thisYear":
      return { from: `${year}-01-01`, to: `${year}-12-31` };
    case "lastYear":
      return { from: `${year - 1}-01-01`, to: `${year - 1}-12-31` };
  }
}

/** "2026-11-01" + 3 -> "2027-02-01". For the first day of a month. */
export function addMonths(firstDay: string, months: number): string {
  const index = Number(firstDay.slice(0, 4)) * 12 + Number(firstDay.slice(5, 7)) - 1 + months;
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, "0")}-01`;
}

/** The first days of so many months. */
export const monthsFrom = (firstDay: string, count: number) =>
  Array.from({ length: count }, (_, i) => addMonths(firstDay, i));
