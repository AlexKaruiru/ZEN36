/**
 * Rows and cells of a CSV file, or of cells copied from a spreadsheet (tabs). Works out the separator by itself and keeps
 * separators and line breaks inside quotes. Blank rows are left out.
 */
export function parseDelimited(text: string): string[][] {
  const source = text.replace(/^\uFEFF/, "");
  const separator = separatorOf(source);
  const rows: string[][] = [];
  let row: string[] = [];
  let cell = "";
  let quoted = false;
  const endRow = () => {
    row.push(cell.trim());
    if (row.some((c) => c !== "")) rows.push(row);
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
      endRow();
    } else {
      cell += c;
    }
  }
  endRow();
  return rows;
}

/** The one that occurs most in the first lines; tabs win, because people do not type them. */
function separatorOf(text: string): string {
  const start = text.split(/\r?\n/, 20).join("\n");
  if (start.includes("\t")) return "\t";
  const count = (c: string) => start.split(c).length;
  return count(";") > count(",") ? ";" : ",";
}

const plain = (header: string) =>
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
