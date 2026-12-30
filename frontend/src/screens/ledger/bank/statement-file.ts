import type { NewStatementLine, StatementLine } from "@/lib/api/ledger/bank";
import { columnsOf, delimitedRows, readDay, readSigned } from "@/lib/delimited";

export interface StatementFile {
  lines: NewStatementLine[];
  /** Rows with an amount that cannot be read; nothing is imported until they are gone. */
  problems: { row: number; reason: "date" | "amount" | "description" }[];
  /** Rows without an amount: balances, page totals. */
  skipped: number;
  /** No row with the column names was found. */
  noHeader: boolean;
}

/** Column names banks use, best first. */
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

/** Reads a statement saved as CSV or copied from a spreadsheet: a date, a description, and one amount or money in and out. */
export function readStatement(text: string): StatementFile {
  const rows = delimitedRows(text);
  const file: StatementFile = { lines: [], problems: [], skipped: 0, noHeader: false };
  const headerAt = rows.findIndex((row) => isUsable(columnsOf(row.cells, names)));
  if (headerAt < 0) return { ...file, noHeader: rows.length > 0 };
  const columns = columnsOf(rows[headerAt]?.cells ?? [], names);

  rows.slice(headerAt + 1).forEach(({ number, cells }) => {
    const cell = (name: keyof Columns) => cells[columns[name] ?? -1] ?? "";
    const amount = amountOf(cell("amount"), cell("moneyIn"), cell("moneyOut"));
    if (amount === 0) {
      file.skipped++;
      return;
    }
    const lineDate = readDay(cell("date"));
    const description = cell("description").replace(/\s+/g, " ").slice(0, 200);
    const reason = Number.isNaN(amount) ? "amount" : !lineDate ? "date" : !description ? "description" : null;
    if (reason || !lineDate) file.problems.push({ row: number, reason: reason ?? "date" });
    else
      file.lines.push({ lineDate, description, reference: cell("reference").slice(0, 50) || null, amount });
  });
  return file;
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
