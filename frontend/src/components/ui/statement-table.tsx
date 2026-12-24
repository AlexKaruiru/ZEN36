import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
import type { Doc, DocTable } from "@/lib/documents/document";
import { textOf } from "@/lib/documents/from-columns";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PreviewButton } from "../documents/preview";
import { Card } from "./card";

/** null leaves the cell empty. */
type Amounts = (number | null)[];

export interface StatementPart {
  title?: string;
  rows?: { id: string; name: ReactNode; amounts: Amounts }[];
  /** Instead of rows when there are none. */
  empty?: string;
  total?: { label: string; amounts: Amounts };
  /** The line the statement is about, such as the net profit. */
  strong?: boolean;
}

/**
 * A financial statement: parts with a heading, rows and a total, read from top to bottom. For lists to search and sort use
 * DataTable. Many columns scroll sideways; the names stay in view.
 */
export function StatementTable({
  label,
  first,
  columns,
  parts,
  period,
}: {
  label: string;
  /** Heading above the names. */
  first: string;
  columns: string[];
  parts: StatementPart[];
  /** "01 Jan 2026 – 31 Dec 2026": adds a "Preview" (PDF, Excel, CSV) of the statement. */
  period?: string;
}) {
  const asDocument = (): Doc => ({
    title: label,
    fileName: `${label} ${period}`,
    facts: [{ label: msg("file.for"), value: period }],
    tables: [statementDocTable(first, columns, parts)],
  });
  const names = "sticky left-0 min-w-40 bg-surface px-3 py-2 text-left sm:px-5";
  const cells = (amounts: Amounts) =>
    amounts.map((amount, i) => (
      <td key={columns[i]} className="whitespace-nowrap px-3 py-2 text-right tabular-nums sm:px-5">
        {amount !== null && formatMoney(amount)}
      </td>
    ));
  const statement = (
    <Card className="overflow-x-auto">
      {/* Separate borders, on the cells: the names stay in view while scrolling and would paint over shared ones. */}
      <table className="w-full border-separate border-spacing-0 text-sm" aria-label={label}>
        <thead className="text-muted">
          <tr>
            <th scope="col" className={cn(names, "font-medium")}>
              {first}
            </th>
            {columns.map((c) => (
              <th key={c} scope="col" className="whitespace-nowrap px-3 py-2 text-right font-medium sm:px-5">
                {c}
              </th>
            ))}
          </tr>
        </thead>
        {parts.map((part, i) => (
          <tbody
            key={part.title ?? part.total?.label ?? `part ${i}`}
            className="[&>tr:first-child>*]:border-line [&>tr:first-child>*]:border-t"
          >
            {part.title && (
              <tr>
                <th
                  scope="rowgroup"
                  colSpan={columns.length + 1}
                  className="px-3 pt-4 pb-1 text-left font-semibold sm:px-5"
                >
                  {part.title}
                </th>
              </tr>
            )}
            {part.rows?.map((row) => (
              <tr key={row.id}>
                <th scope="row" className={cn(names, "font-normal")}>
                  {row.name}
                </th>
                {cells(row.amounts)}
              </tr>
            ))}
            {part.rows?.length === 0 && part.empty && (
              <tr>
                <td colSpan={columns.length + 1} className="px-3 py-2 text-muted sm:px-5">
                  {part.empty}
                </td>
              </tr>
            )}
            {part.total && (
              <tr className={cn("font-semibold", part.strong ? "text-base" : "*:border-line *:border-t")}>
                <th scope="row" className={names}>
                  {part.total.label}
                </th>
                {cells(part.total.amounts)}
              </tr>
            )}
          </tbody>
        ))}
      </table>
    </Card>
  );
  if (period === undefined) return statement;
  return (
    <div className="space-y-3">
      <div className="flex justify-end">
        <PreviewButton of={asDocument} />
      </div>
      {statement}
    </div>
  );
}

/** A statement for a file: headings and totals as strong rows. */
export function statementDocTable(first: string, columns: string[], parts: StatementPart[]): DocTable {
  return {
    columns: [{ label: first }, ...columns.map((label) => ({ label, kind: "money" as const }))],
    rows: parts.flatMap((part) => [
      ...(part.title ? [{ cells: [part.title], strong: true }] : []),
      ...(part.rows ?? []).map((r) => ({ cells: [textOf(r.name), ...r.amounts] })),
      ...(part.rows?.length === 0 && part.empty ? [{ cells: [part.empty] }] : []),
      ...(part.total ? [{ cells: [part.total.label, ...part.total.amounts], strong: true }] : []),
    ]),
  };
}
