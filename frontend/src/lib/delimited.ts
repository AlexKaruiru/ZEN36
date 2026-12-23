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
