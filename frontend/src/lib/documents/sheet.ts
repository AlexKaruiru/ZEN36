import { formatDate, formatMoney, formatNumber } from "../format";
import { type CellValue, type ColumnKind, type Doc, type DocTable, filledFacts, isNumeric } from "./document";

/** One row of the spreadsheet. The preview, Excel and CSV are all made from these, so they cannot differ. */
export interface SheetRow {
  kind: "title" | "fact" | "gap" | "section" | "head" | "row" | "strong" | "total" | "note";
  cells: CellValue[];
  kinds?: (ColumnKind | undefined)[];
}

/** As people read it. */
export function cellText(value: CellValue, kind?: ColumnKind): string {
  if (value === null || value === undefined) return "";
  if (typeof value === "number") return kind === "money" ? formatMoney(value) : formatNumber(value);
  return kind === "date" && isDay(value) ? formatDate(value) : value;
}

const isDay = (text: string) => /^\d{4}-\d{2}-\d{2}$/.test(text);

function tableRows(table: DocTable): SheetRow[] {
  const kinds = table.columns.map((c) => c.kind);
  return [
    { kind: "head", cells: table.columns.map((c) => c.label), kinds },
    ...table.rows.map((r): SheetRow => ({ kind: r.strong ? "strong" : "row", cells: r.cells, kinds })),
    ...(table.total ? [{ kind: "total" as const, cells: table.total, kinds }] : []),
  ];
}

export function sheetRows(doc: Doc): SheetRow[] {
  const gap: SheetRow = { kind: "gap", cells: [] };
  const rows: SheetRow[] = [
    { kind: "title", cells: [[doc.title, doc.number].filter(Boolean).join(" ")] },
    ...(doc.mark ? [{ kind: "note" as const, cells: [doc.mark] }] : []),
    ...filledFacts(doc).map(
      (f): SheetRow => ({ kind: "fact", cells: [f.label, f.value], kinds: ["text", "date"] }),
    ),
  ];
  for (const table of doc.tables) {
    rows.push(gap);
    if (table.title) rows.push({ kind: "section", cells: [table.title] });
    rows.push(...tableRows(table));
  }
  // Under the last amounts, with the name in the column before.
  const last = doc.tables.at(-1);
  const at = Math.max(1, last ? last.columns.length - 1 : 1);
  for (const sum of doc.sums ?? []) {
    const cells: CellValue[] = Array(at + 1).fill(null);
    const kinds: ColumnKind[] = Array(at + 1).fill("text");
    cells[at - 1] = sum.label;
    cells[at] = sum.value;
    kinds[at] = "money";
    rows.push({ kind: sum.strong ? "strong" : "row", cells, kinds });
  }
  const notes = (doc.notes ?? []).filter((n): n is string => Boolean(n));
  if (notes.length) rows.push(gap, ...notes.map((n): SheetRow => ({ kind: "note", cells: [n] })));
  return rows;
}

/** Text that a spreadsheet would run as a formula gets a leading '. */
function csvCell(value: CellValue): string {
  if (value === null || value === undefined) return "";
  const text = String(value);
  const safe = typeof value === "string" && /^[=+\-@\t\r]/.test(text) ? `'${text}` : text;
  return /[",\r\n]/.test(safe) ? `"${safe.replaceAll('"', '""')}"` : safe;
}

/** Only the tables, for other programs to read; UTF-8 with a mark so that Excel opens it right. */
export function toCsv(doc: Doc): Blob {
  const tables = doc.tables.map((t) =>
    tableRows(t)
      .map((r) => r.cells.map(csvCell).join(","))
      .join("\r\n"),
  );
  return new Blob([`\uFEFF${tables.join("\r\n\r\n")}\r\n`], { type: "text/csv;charset=utf-8" });
}

const xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

export async function toExcel(doc: Doc): Promise<Blob> {
  const { default: ExcelJS } = await import("exceljs");
  const book = new ExcelJS.Workbook();
  const sheet = book.addWorksheet((doc.number ?? doc.title).replace(/[\\/?*[\]:]/g, " ").slice(0, 31));
  const widths: number[] = [];
  const grey = { type: "pattern", pattern: "solid", fgColor: { argb: "FFE5E7EB" } } as const;
  for (const { kind, cells, kinds } of sheetRows(doc)) {
    const row = sheet.addRow([]);
    cells.forEach((value, i) => {
      if (value === null || value === undefined) return;
      const cell = row.getCell(i + 1);
      const as = kind === "head" ? undefined : kinds?.[i];
      if (as === "date" && typeof value === "string" && isDay(value)) {
        cell.value = new Date(`${value}T00:00:00Z`);
        cell.numFmt = "dd mmm yyyy";
      } else {
        cell.value = value;
        if (as === "money" && typeof value === "number") cell.numFmt = "#,##0.00##";
      }
      if (isNumeric(kinds?.[i])) cell.alignment = { horizontal: "right" };
      if (kind === "head") cell.fill = grey;
      if (kind === "total") cell.border = { top: { style: "medium" } };
      // A long title or note runs over the cells beside it.
      if (kinds) widths[i] = Math.min(60, Math.max(widths[i] ?? 10, cellText(value, as).length + 2));
    });
    if (kind === "title") row.font = { bold: true, size: 14 };
    else if (kind !== "row" && kind !== "note" && kind !== "fact") row.font = { bold: true };
  }
  widths.forEach((width, i) => {
    sheet.getColumn(i + 1).width = width;
  });
  return new Blob([await book.xlsx.writeBuffer()], { type: xlsx });
}
