import Papa from "papaparse";
import { type Report, type ReportRun, reportsApi } from "@/lib/api/reports/reports";
import type { CellValue, Doc } from "@/lib/documents/document";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { sayValues } from "./parameters";

const kinds = { Money: "money", Number: "number", Date: "date" } as const;

/** Back to what the backend wrote: numbers, days, and text without the ' that keeps a spreadsheet from running it. */
function cellOf(text: string, type?: string): CellValue {
  if (text === "") return null;
  if ((type === "Money" || type === "Number") && !Number.isNaN(Number(text))) return Number(text);
  if (type === "Date" && text.length === 16) return formatDateTime(`${text.replace(" ", "T")}:00Z`); // a moment, in UTC
  return /^'[=+\-@\t\r]/.test(text) ? text.slice(1) : text;
}

/**
 * The file the backend made and keeps (every row, with a checksum) as a document to preview: the PDF and Excel hold exactly
 * those figures. `report` is missing when the user may no longer run it; its cells are plain text then.
 */
export async function runPaper(run: ReportRun, report?: Report, notes: string[] = []): Promise<Doc> {
  const text = (await reportsApi.text(run)).replace(/^\uFEFF/, "");
  const [labels = [], ...lines] = Papa.parse<string[]>(text, { skipEmptyLines: "greedy" }).data;
  // Columns may have changed since an old file was made.
  const columns = report?.columns.length === labels.length ? report.columns : null;
  const type = (i: number) => columns?.[i]?.type;
  const cells = lines.map((line) => line.map((t, i) => cellOf(t, type(i))));
  return {
    title: report?.name ?? run.reportCode,
    fileName: run.fileName?.replace(/\.csv$/, ""),
    facts: [
      { label: msg("file.for"), value: sayValues(report, run.parameters) },
      { label: msg("rpt.made"), value: formatDateTime(run.startedAt) },
    ],
    tables: [
      {
        columns: labels.map((label, i) => ({ label, kind: kinds[type(i) as keyof typeof kinds] ?? "text" })),
        rows: cells.slice(0, run.rowCount).map((c) => ({ cells: c })),
        total: cells[run.rowCount], // the line after the rows, when the report has totals
      },
    ],
    notes,
  };
}
