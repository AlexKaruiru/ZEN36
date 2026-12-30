/** A row of a file, with the number a spreadsheet shows beside it. */
export interface FileRow {
  number: number;
  cells: string[];
}

/**
 * Rows and cells of a CSV file, or of cells copied from a spreadsheet (tabs). Works out the separator by itself and keeps
 * separators and line breaks inside quotes. Blank rows are left out, but counted.
 */
export function delimitedRows(text: string): FileRow[] {
  const source = text.replace(/^\uFEFF/, "");
  const separator = separatorOf(source);
  const rows: FileRow[] = [];
  let number = 0;
  let row: string[] = [];
  let cell = "";
  let quoted = false;
  const endRow = () => {
    row.push(cell.trim());
    number++;
    if (row.some((c) => c !== "")) rows.push({ number, cells: row });
    row = [];
    cell = "";
  };
  for (let i = 0; i < source.length; i++) {
    const c = source[i];
    if (quoted) {
      if (c !== '"') cell += c;
      else if (source[i + 1] === '"') cell += source[i++];
      else quoted = false;
    } else if (c === '"' && cell.trim() === "") {
      cell = "";
      quoted = true;
    } else if (c === separator) {
      row.push(cell.trim());
      cell = "";
    } else if (c === "\n" || c === "\r") {
      if (c === "\r" && source[i + 1] === "\n") i++; // one line break, not two
      endRow();
    } else {
      cell += c;
    }
  }
  endRow();
  return rows;
}

export const parseDelimited = (text: string): string[][] => delimitedRows(text).map((r) => r.cells);

/** The text of a file: UTF-8, or what Excel on Windows writes when asked for plain "CSV". */
export async function readText(file: File): Promise<string> {
  const bytes = await file.arrayBuffer();
  try {
    return new TextDecoder("utf-8", { fatal: true }).decode(bytes);
  } catch {
    return new TextDecoder("windows-1252").decode(bytes);
  }
}

/** The one that occurs most in the first lines; tabs win, because people do not type them. */
function separatorOf(text: string): string {
  const start = text.split(/\r?\n/, 20).join("\n");
  if (start.includes("\t")) return "\t";
  const count = (c: string) => start.split(c).length;
  return count(";") > count(",") ? ";" : ",";
}

/** A heading in lower case letters, words apart. */
export const plain = (header: string) =>
  header
    .toLowerCase()
    .replace(/\(.*?\)/g, "")
    .replace(/[^a-z]+/g, " ")
    .trim();

/**
 * Which column is which, by the names people give them (best first) in the row with the headings. Compared in lower case
 * without what stands in brackets: "Debit (KES)" is "debit".
 */
export function columnsOf<K extends string>(
  row: string[],
  names: Record<K, string[]>,
): Partial<Record<K, number>> {
  const headers = row.map(plain);
  const found: Partial<Record<K, number>> = {};
  for (const key of Object.keys(names) as K[]) {
    const name = names[key].find((n) => headers.includes(n));
    if (name) found[key] = headers.indexOf(name);
  }
  return found;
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
