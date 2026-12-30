import { columnsOf, delimitedRows, type FileRow, readDay, readSigned, readText } from "@/lib/delimited";
import { msg } from "@/lib/i18n/msg";
import type { ImportColumn, ImportKind } from "./kinds";

/** One value of a row as the backend wants it. */
type Value = string | number | boolean | null;

export interface ReadRow {
  /** As the spreadsheet shows it. */
  number: number;
  values: Record<string, Value>;
}

export interface RowProblem {
  row: number;
  /** The record's code, as far as it could be read. */
  record: string;
  message: string;
}

export interface FoundColumns {
  /** The rows below the headings. */
  rows: FileRow[];
  /** Where each column stands. */
  at: Partial<Record<string, number>>;
  /** Headings of the file that mean nothing here. */
  unused: string[];
}

export class UnreadableFile extends Error {}

type Cell = import("exceljs").Cell;

/** What a person sees in the cell, but days as 2026-12-31 and amounts without rounding. */
function cellText({ value, numFmt }: Pick<Cell, "value" | "numFmt">): string {
  if (value === null || value === undefined) return "";
  if (value instanceof Date) return value.toISOString().slice(0, 10);
  if (typeof value === "number" && /^0+$/.test(numFmt ?? ""))
    return String(value).padStart(numFmt.length, "0");
  if (typeof value !== "object") return String(value).trim();
  if ("richText" in value)
    return value.richText
      .map((t) => t.text)
      .join("")
      .trim();
  if ("hyperlink" in value) return cellText({ value: value.text, numFmt });
  if ("result" in value) return cellText({ value: value.result as Cell["value"], numFmt });
  return ""; // #REF! and the like
}

/** The sheets of an Excel or CSV file. */
export async function readSheets(file: File): Promise<FileRow[][]> {
  if (!/\.xlsx$/i.test(file.name)) {
    const text = await readText(file);
    // Old .xls files, pictures and so on.
    if (/\.xls[a-z]?$/i.test(file.name) || text.includes("\0")) throw new UnreadableFile();
    return [delimitedRows(text)];
  }
  const { default: ExcelJS } = await import("exceljs");
  const book = new ExcelJS.Workbook();
  try {
    await book.xlsx.load(await file.arrayBuffer());
  } catch {
    throw new UnreadableFile();
  }
  return book.worksheets.map((sheet) => {
    const rows: FileRow[] = [];
    sheet.eachRow((row, number) => {
      const cells: string[] = [];
      row.eachCell({ includeEmpty: true }, (cell, at) => {
        cells[at - 1] = cellText(cell);
      });
      if (cells.some((c) => c !== "")) rows.push({ number, cells });
    });
    return rows;
  });
}

const heading = (column: ImportColumn) => msg(column.label);

/** The row with the headings may stand below a title; of several sheets the first with headings counts. */
export function findColumns(kind: ImportKind, sheets: FileRow[][]): FoundColumns | null {
  const names = Object.fromEntries(
    kind.columns.map((c) => [
      c.key,
      [
        heading(c)
          .toLowerCase()
          .replace(/\(.*?\)/g, "")
          .replace(/[^a-z]+/g, " ")
          .trim(),
        ...c.names,
      ],
    ]),
  );
  for (const rows of sheets) {
    let best = -1;
    let most = 1; // one word in common can be chance
    rows.slice(0, 20).forEach((row, i) => {
      const found = Object.keys(columnsOf(row.cells, names)).length;
      if (found > most) [best, most] = [i, found];
    });
    const head = rows[best];
    if (!head) continue;
    const at = columnsOf(head.cells, names);
    const used = new Set(Object.values(at));
    return { rows: rows.slice(best + 1), at, unused: head.cells.filter((c, i) => c && !used.has(i)) };
  }
  return null;
}

/** undefined: it cannot be read. */
function readValue(column: ImportColumn, text: string): Value | undefined {
  if (column.choices) {
    const said = text.toLowerCase();
    return Object.entries(column.choices).find(([, words]) =>
      words.some((w) => w.toLowerCase() === said),
    )?.[0];
  }
  if (column.type === "yesNo") {
    const said = text.toLowerCase();
    if (["yes", "y", "true", "1"].includes(said)) return true;
    return ["no", "n", "false", "0"].includes(said) ? false : undefined;
  }
  if (column.type === "day") return readDay(text) ?? undefined;
  if (column.type === "number" || column.type === "whole") {
    const number = readSigned(text.replace(/\s*days?$/i, ""));
    return Number.isNaN(number) || (column.type === "whole" && !Number.isInteger(number))
      ? undefined
      : number;
  }
  return text;
}

const wrong = (column: ImportColumn, text: string) => {
  const name = heading(column);
  if (column.choices) {
    const words = Object.values(column.choices).map((w) => w[0]);
    return msg("import.bad.choice", { column: name, text, choices: words.join(", ") });
  }
  return msg(`import.bad.${column.type ?? "text"}`, { column: name, text });
};

/**
 * Every row as the backend wants it, and what cannot be sent. `shared`: typed once, for rows where the file says nothing;
 * `untyped` are the columns still waiting for that, said once and not for every row.
 */
export function readRows(kind: ImportKind, found: FoundColumns, shared: Record<string, string>) {
  const rows: ReadRow[] = [];
  const problems: RowProblem[] = [];
  const untyped = new Set<string>();
  for (const { number, cells } of found.rows) {
    const values: ReadRow["values"] = {};
    const messages: string[] = [];
    for (const column of kind.columns) {
      const text = cells[found.at[column.key] ?? -1] || shared[column.key]?.trim() || "";
      const value = text ? readValue(column, text) : null;
      values[column.key] = value ?? null;
      if (value === undefined) messages.push(wrong(column, text));
      else if (value === null && column.required) {
        if (column.shared) untyped.add(column.key);
        else messages.push(msg("import.missing", { column: heading(column) }));
      }
    }
    rows.push({ number, values });
    const record = String(values[kind.id] ?? "");
    for (const message of messages) problems.push({ row: number, record, message });
  }
  return { rows, problems, untyped };
}

/** Columns to type once: the file does not have them, or leaves them empty somewhere. */
export const toShare = (kind: ImportKind, found: FoundColumns) =>
  kind.columns.filter((c) => {
    if (!c.shared) return false;
    const at = found.at[c.key];
    return at === undefined || found.rows.some((r) => !r.cells[at]);
  });

/** Headings to fill in on the first sheet, what they mean on the second. */
export async function makeTemplate(kind: ImportKind): Promise<Blob> {
  const { default: ExcelJS } = await import("exceljs");
  const book = new ExcelJS.Workbook();
  const sheet = book.addWorksheet(msg("import.template.sheet"));
  sheet.columns = kind.columns.map((c) => ({
    header: heading(c) + (c.required ? " *" : ""),
    width: Math.max(14, heading(c).length + 4),
    // Codes and phone numbers keep the zeros they start with.
    style: { numFmt: c.type === "day" ? "yyyy-mm-dd" : c.type ? "General" : "@" },
  }));
  sheet.getRow(1).font = { bold: true };
  sheet.views = [{ state: "frozen", ySplit: 1 }];
  const help = book.addWorksheet(msg("import.template.help"));
  help.columns = [{ width: 28 }, { width: 12 }, { width: 50 }, { width: 26 }];
  help.addRow([
    msg("import.template.column"),
    msg("import.template.required"),
    msg("import.template.what"),
    msg("import.template.example"),
  ]).font = { bold: true };
  for (const c of kind.columns) {
    const what = c.choices
      ? msg("import.what.choice", {
          choices: Object.values(c.choices)
            .map((w) => w[0])
            .join(", "),
        })
      : msg(`import.what.${c.type ?? "text"}`);
    help.addRow([heading(c), msg(c.required ? "common.yes" : "common.no"), what, c.example]);
  }
  return new Blob([await book.xlsx.writeBuffer()], {
    type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  });
}
