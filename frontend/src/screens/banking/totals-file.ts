import type { NewGlLine } from "@/lib/api/banking/banking";
import { columnsOf, parseDelimited, readSigned } from "@/lib/delimited";

export interface TotalsFile {
  lines: NewGlLine[];
  debit: number;
  credit: number;
  /** Rows that cannot be read; nothing is imported until they are gone. */
  problems: { row: number; reason: "account" | "amount" }[];
  /** Rows without an amount, and the row with the totals. */
  skipped: number;
  /** No row with the column names was found. */
  noHeader: boolean;
}

/** Column names core banking systems use, best first. */
const names = {
  account: [
    "account",
    "account code",
    "account no",
    "account number",
    "gl account",
    "gl code",
    "gl",
    "ledger code",
    "code",
  ],
  name: ["name", "account name", "gl name", "description", "account title"],
  debit: ["debit", "debits", "total debit", "debit amount", "dr"],
  credit: ["credit", "credits", "total credit", "credit amount", "cr"],
};

/** Adding up in cents, or 0.1 + 0.2 would not equal 0.3. */
const cents = (amount: number) => Math.round(amount * 100);
const isMoney = (amount: number) => amount >= 0 && Math.abs(amount * 100 - cents(amount)) < 1e-4;

/** Reads a day's totals saved as CSV or copied from a spreadsheet: an account, a debit and a credit on each row. */
export function readTotals(text: string): TotalsFile {
  const rows = parseDelimited(text);
  const file: TotalsFile = { lines: [], debit: 0, credit: 0, problems: [], skipped: 0, noHeader: false };
  const headerAt = rows.findIndex((row) => {
    const c = columnsOf(row, names);
    return c.account !== undefined && c.debit !== undefined && c.credit !== undefined;
  });
  if (headerAt < 0) return { ...file, noHeader: rows.length > 0 };
  const columns = columnsOf(rows[headerAt] ?? [], names);
  rows.slice(headerAt + 1).forEach((cells, i) => {
    const cell = (name: keyof typeof names) => cells[columns[name] ?? -1] ?? "";
    const amount = (name: "debit" | "credit") => (cell(name) ? readSigned(cell(name)) : 0);
    const coreAccount = cell("account").toUpperCase();
    const [debit, credit] = [amount("debit"), amount("credit")];
    if ((debit === 0 && credit === 0) || /^((GRAND |SUB)?TOTALS?)?$/.test(coreAccount)) {
      file.skipped++;
      return;
    }
    const reason = !/^[A-Z0-9\-/_.]{1,40}$/.test(coreAccount)
      ? "account"
      : isMoney(debit) && isMoney(credit)
        ? null
        : "amount";
    if (reason) file.problems.push({ row: headerAt + i + 2, reason });
    else file.lines.push({ coreAccount, name: cell("name").slice(0, 200) || null, debit, credit });
  });
  const sum = (side: "debit" | "credit") => file.lines.reduce((total, l) => total + cents(l[side]), 0) / 100;
  return { ...file, debit: sum("debit"), credit: sum("credit") };
}
