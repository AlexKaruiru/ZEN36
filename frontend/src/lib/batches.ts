import type { components } from "./api/schema";
import { formatDate, formatNumber, parseAmount } from "./format";

export type BatchQuantity = components["schemas"]["BatchQuantity"];

/** One batch while it is typed. */
export interface BatchLine {
  key: number;
  batch: string;
  expiryDate: string;
  quantity: string;
  /** Known to the system: number and date stay; so many of it are there. */
  held?: number;
}

export const emptyBatch = (key = 1): BatchLine => ({ key, batch: "", expiryDate: "", quantity: "" });

export const batchLines = (saved: BatchQuantity[]): BatchLine[] =>
  saved.map((b, i) => ({
    key: i + 1,
    batch: b.batch,
    expiryDate: b.expiryDate ?? "",
    quantity: String(b.quantity),
  }));

export const together = (lines: BatchLine[]) =>
  Number(lines.reduce((sum, l) => sum + (parseAmount(l.quantity) || 0), 0).toFixed(4));

/** What the API gets. With a total, the one batch without a quantity is the rest of it; without, such a batch is left out. */
export function toBatches(lines: BatchLine[], total?: number): BatchQuantity[] {
  const open = lines.filter((l) => !l.quantity.trim());
  const rest =
    total !== undefined && open.length === 1 ? Number((total - together(lines)).toFixed(4)) : undefined;
  return lines
    .filter((l) => l.quantity.trim() || total !== undefined)
    .map((l) => ({
      batch: l.batch.trim(),
      expiryDate: l.expiryDate || null,
      quantity: l.quantity.trim() ? parseAmount(l.quantity) : (rest ?? 0),
    }));
}

/** "A1, 31 Jan 2027: 10", for a list or on paper. */
export const batchText = ({ batch, expiryDate, quantity }: BatchQuantity) =>
  `${batch}${expiryDate ? `, ${formatDate(expiryDate)}` : ""}: ${formatNumber(quantity)}`;
