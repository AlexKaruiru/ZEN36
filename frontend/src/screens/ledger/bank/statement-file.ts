import type { NewStatementLine, StatementLine } from "@/lib/api/ledger/bank";
import { parseDelimited } from "@/lib/delimited";

export interface StatementFile {
  lines: NewStatementLine[];
  /** Rows with an amount that cannot be read; nothing is imported until they are gone. */
  problems: { row: number; reason: "date" | "amount" | "description" }[];
  /** Rows without an amount: balances, page totals. */
  skipped: number;
  /** No row with the column names was found. */
  noHeader: boolean;
}

/** Column names banks use, best first. Compared in lower case without what stands in brackets: "Debit (KES)" is "debit". */
const names = {
  date: [
    "date",
    "transaction date",
    "trans date",
    "txn date",
    "posting date",
    "completion time",
    "value date",
  ],
  description: [
    "description",
    "details",
    "transaction details",
    "narration",
    "narrative",
    "particulars",
    "remarks",
  ],
  reference: [
    "reference",
    "ref",
    "ref no",
    "reference no",
    "reference number",
    "transaction ref",
    "receipt no",
    "cheque no",
  ],
  amount: ["amount", "transaction amount"],
  moneyIn: ["credit", "credits", "credit amount", "money in", "paid in", "deposit", "deposits"],
  moneyOut: ["debit", "debits", "debit amount", "money out", "withdrawn", "withdrawal", "withdrawals"],
};
type Columns = Partial<Record<keyof typeof names, number>>;

const plain = (header: string) =>
  header
    .toLowerCase()
    .replace(/\(.*?\)/g, "")
    .replace(/[^a-z]+/g, " ")
    .trim();

/** Reads a statement saved as CSV or copied from a spreadsheet: a date, a description, and one amount or money in and out. */
export function readStatement(text: string): StatementFile {
  const rows = parseDelimited(text);
  const file: StatementFile = { lines: [], problems: [], skipped: 0, noHeader: false };
  const headerAt = rows.findIndex((row) => isUsable(columnsOf(row)));
  if (headerAt < 0) return { ...file, noHeader: rows.length > 0 };
  const columns = columnsOf(rows[headerAt] ?? []);

  rows.slice(headerAt + 1).forEach((cells, i) => {
    const cell = (name: keyof Columns) => cells[columns[name] ?? -1] ?? "";
    const amount = amountOf(cell("amount"), cell("moneyIn"), cell("moneyOut"));
    if (amount === 0) {
      file.skipped++;
      return;
    }
    const lineDate = readDay(cell("date"));
    const description = cell("description").replace(/\s+/g, " ").slice(0, 200);
    const reason = Number.isNaN(amount) ? "amount" : !lineDate ? "date" : !description ? "description" : null;
    if (reason || !lineDate) file.problems.push({ row: headerAt + i + 2, reason: reason ?? "date" });
    else
      file.lines.push({ lineDate, description, reference: cell("reference").slice(0, 50) || null, amount });
  });
  return file;
}

function columnsOf(row: string[]): Columns {
  const headers = row.map(plain);
  const found: Columns = {};
  for (const key of Object.keys(names) as (keyof typeof names)[]) {
    const name = names[key].find((n) => headers.includes(n));
    if (name) found[key] = headers.indexOf(name);
  }
  return found;
}

const isUsable = (c: Columns) =>
  c.date !== undefined &&
  c.description !== undefined &&
  (c.amount !== undefined || (c.moneyIn !== undefined && c.moneyOut !== undefined));

/** Money in positive, money out negative; 0 when there is none; NaN when it cannot be read. */
function amountOf(amount: string, moneyIn: string, moneyOut: string): number {
  if (amount) return readSigned(amount);
  const income = moneyIn ? readSigned(moneyIn) : 0;
  const outgoing = moneyOut ? readSigned(moneyOut) : 0;
  if (income && outgoing) return Number.NaN; // which one is it?
  return income || (outgoing && -Math.abs(outgoing)); // some banks show money out with a minus
}

/** "1,200.50", "-1200.5", "(1,200.50)", "KES 1,200.50", "1,200.50 DR". */
export function readSigned(text: string): number {
  const match = /^(\()?([A-Z]{3})?([-+])?([\d,]*\.?\d*)(\))?(CR|DR)?$/i.exec(text.replace(/\s/g, ""));
  const digits = match?.[4]?.replace(/,/g, "") ?? "";
  if (!/\d/.test(digits)) return text.trim() === "-" ? 0 : Number.NaN;
  const minus = match?.[1] || match?.[3] === "-" || match?.[6]?.toUpperCase() === "DR";
  return minus ? -Number(digits) : Number(digits);
}

const months = ["jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec"];

/** "2026-12-03", "03/12/2026", "3-Dec-26", with or without a time -> "2026-12-03". The day comes before the month. */
export function readDay(text: string): string | null {
  const day = text.trim().replace(/[T ]+\d{1,2}:\d{2}.*$/, "");
  const iso = /^(\d{4})[-/.](\d{1,2})[-/.](\d{1,2})$/.exec(day);
  if (iso) return asDay(Number(iso[1]), Number(iso[2]), Number(iso[3]));
  const local = /^(\d{1,2})[-/. ]+(\d{1,2}|[a-z]{3,9})[-/., ]+(\d{2}|\d{4})$/i.exec(day);
  if (!local) return null;
  const month = Number(local[2]) || months.indexOf(String(local[2]).slice(0, 3).toLowerCase()) + 1;
  const year = Number(local[3]);
  return asDay(year < 100 ? 2000 + year : year, month, Number(local[1]));
}

/** null for a day that does not exist, such as 31 February. */
function asDay(year: number, month: number, day: number): string | null {
  const date = new Date(Date.UTC(year, month - 1, day));
  return date.getUTCMonth() === month - 1 && date.getUTCDate() === day
    ? date.toISOString().slice(0, 10)
    : null;
}

/**
 * Which of the lines are on the statement already, from an earlier import. Two equal lines on one day can be right (two
 * equal fees), so as many are taken for repeats as are there already. Banks leave the reference out of some exports, so a
 * line without one also repeats a line that has one; two different references are two lines.
 */
export function importedBefore(lines: NewStatementLine[], existing: StatementLine[]): Set<NewStatementLine> {
  const key = (l: NewStatementLine) => JSON.stringify([l.lineDate, l.amount, l.description]);
  const left = new Map<string, (string | null)[]>();
  for (const l of existing) left.set(key(l), [...(left.get(key(l)) ?? []), l.reference ?? null]);
  const repeats = new Set<NewStatementLine>();
  const take = (same: (a: string | null, b: string | null) => boolean) => {
    for (const l of lines) {
      const references = left.get(key(l));
      if (!references || repeats.has(l)) continue;
      const at = references.findIndex((r) => same(r, l.reference ?? null));
      if (at < 0) continue;
      references.splice(at, 1);
      repeats.add(l);
    }
  };
  // Exact ones first, so that a line without a reference does not take the place of one that has it.
  take((a, b) => a === b);
  take((a, b) => !a || !b);
  return repeats;
}
