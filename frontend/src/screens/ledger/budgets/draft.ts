import type { Budget, BudgetLineRequest } from "@/lib/api/ledger/finance";
import { parseAmount } from "@/lib/format";

/** A budget line while it is being typed. */
export interface DraftLine {
  key: number;
  accountCode: string;
  /** For the whole budget; the backend spreads it evenly while `months` is null. */
  total: string;
  months: string[] | null;
}

export const blankLine = (key: number): DraftLine => ({ key, accountCode: "", total: "", months: null });

/** A total over so many months, as the backend spreads it: the last month takes the rounding rest. */
export function spread(total: number, count: number, decimals: number): number[] {
  const unit = 10 ** decimals;
  const all = Math.round(total * unit);
  const each = Math.trunc(all / count);
  return Array.from({ length: count }, (_, i) => (i < count - 1 ? each : all - each * (count - 1)) / unit);
}

export const sumOf = (amounts: number[]) =>
  Math.round(amounts.reduce((sum, a) => sum + a, 0) * 10_000) / 10_000;

/** The amount as typed before; a spread total stays a total. */
export function draftOf(budget: Budget, decimals: number): DraftLine[] {
  return budget.lines.map((line, key) => ({
    key,
    accountCode: line.accountCode,
    total: String(line.total),
    months:
      spread(line.total, budget.months, decimals).join() === line.amounts.join()
        ? null
        : line.amounts.map(String),
  }));
}

/** Typing one month: the total follows. */
export function setMonth(line: DraftLine, index: number, value: string): DraftLine {
  const months = (line.months ?? []).map((m, i) => (i === index ? value : m));
  return { ...line, months, total: String(sumOf(months.map((m) => parseAmount(m) || 0))) };
}

export const toRequest = (lines: DraftLine[]): BudgetLineRequest[] =>
  lines.map((l) =>
    l.months
      ? { accountCode: l.accountCode, amounts: l.months.map((m) => parseAmount(m) || 0) }
      : { accountCode: l.accountCode, total: parseAmount(l.total) || 0 },
  );
