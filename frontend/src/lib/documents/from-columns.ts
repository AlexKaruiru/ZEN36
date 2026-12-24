import { isValidElement, type ReactNode } from "react";
import type { CellValue, ColumnKind, DocTable } from "./document";

/** What DataTable's columns have that matters here; kept loose so that columns of any row fit. */
interface AnyColumn {
  id?: string;
  header: string;
  accessorKey?: unknown;
  accessorFn?: unknown;
  cell?: unknown;
}

/** The words in what a cell draws. Buttons and pictures are left out; small components such as badges are asked what they draw. */
export function textOf(node: ReactNode): string {
  if (typeof node === "string") return node;
  if (typeof node === "number") return String(node);
  if (Array.isArray(node)) {
    return node.reduce<string>((text, child) => {
      const next = textOf(child);
      const below =
        isValidElement<{ className?: string }>(child) && /\bblock\b/.test(child.props.className ?? "");
      return text && next && below ? `${text}, ${next}` : text + next;
    }, "");
  }
  if (!isValidElement<{ children?: ReactNode; onClick?: unknown }>(node)) return "";
  const { type, props } = node;
  if (type === "button" || props.onClick) return "";
  if (props.children !== undefined && props.children !== null) return textOf(props.children);
  if (typeof type !== "function") return "";
  try {
    return textOf((type as (p: unknown) => ReactNode)(props));
  } catch {
    return ""; // it needs the page around it
  }
}

const day = /^\d{4}-\d{2}-\d{2}$/;
const written = /^-?[\d,]+(\.\d+)?$/;

/** The columns and rows of a list on the screen as a table for a file: amounts as numbers, days as days, the rest as shown. */
export function tableOf<T>(columns: readonly object[], rows: readonly T[], title?: string): DocTable {
  const made = (columns as readonly AnyColumn[]).map((column) => {
    const raw = rows.map((row, i): unknown =>
      typeof column.accessorFn === "function"
        ? column.accessorFn(row, i)
        : typeof column.accessorKey === "string"
          ? (row as Record<string, unknown>)[column.accessorKey]
          : undefined,
    );
    const texts = rows.map((original, i) =>
      typeof column.cell === "function"
        ? textOf(column.cell({ row: { original, index: i }, getValue: () => raw[i] })).trim()
        : typeof raw[i] === "number" || typeof raw[i] === "string"
          ? String(raw[i])
          : "",
    );
    const filled = raw.filter((v) => v !== null && v !== undefined && v !== "");
    let kind: ColumnKind = "text";
    let values: CellValue[] = texts;
    if (filled.length > 0 && filled.every((v) => typeof v === "string" && day.test(v))) {
      kind = "date";
      values = raw as CellValue[];
    } else if (
      texts.some(Boolean) &&
      texts.every((t) => t === "" || written.test(t)) &&
      (column as { meta?: { numeric?: boolean } }).meta?.numeric
    ) {
      kind = texts.some((t) => /\.\d{2}/.test(t)) ? "money" : "number";
      values = texts.map((t, i) =>
        t === "" ? null : typeof raw[i] === "number" ? (raw[i] as number) : Number(t.replaceAll(",", "")),
      );
    }
    return { label: column.header, kind, values };
  });
  // A column of buttons has nothing to print.
  const used = made.filter((c) => rows.length === 0 || c.values.some((v) => v !== null && v !== ""));
  return {
    title,
    columns: used.map(({ label, kind }) => ({ label, kind })),
    rows: rows.map((_, i) => ({ cells: used.map((c) => c.values[i]) })),
  };
}
