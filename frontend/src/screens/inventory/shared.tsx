import { ArrowDownToLine, ArrowRightLeft, ArrowUpFromLine, ClipboardCheck } from "lucide-react";
import type { StockDocument, StockKind } from "@/lib/api/inventory/stock";

export const paths = {
  items: "/inv/items",
  documents: "/inv/stock-documents",
  offers: "/inv/offers",
  onTheWay: "/inv/on-the-way",
};

export const batchPath = (b: { itemCode: string; batch: string }) =>
  `/inv/batches/${encodeURIComponent(b.itemCode)}/${encodeURIComponent(b.batch)}`;

/** The kinds of stock document with a form of their own, each with its own permission. */
export const kinds = {
  Receipt: { icon: ArrowDownToLine, permission: "inv.receipts.edit", path: `${paths.documents}/new/receipt` },
  Issue: { icon: ArrowUpFromLine, permission: "inv.issues.edit", path: `${paths.documents}/new/issue` },
  Transfer: {
    icon: ArrowRightLeft,
    permission: "inv.transfers.edit",
    path: `${paths.documents}/new/transfer`,
  },
  Count: { icon: ClipboardCheck, permission: "inv.counts.edit", path: `${paths.documents}/new/count` },
} satisfies Record<StockKind, unknown>;

export const allKinds = Object.keys(kinds) as StockKind[];
/** After a stock document: what is on hand, and the ledger. */
export const refresh = [["inv"], ["ledger"]];

type Line = StockDocument["lines"][number];

/** The API gives values without a sign; in a count, what was missing takes value away. */
export const lineValue = (l: Line) => (l.value !== null && (l.quantityChange ?? 0) < 0 ? -l.value : l.value);

/** What the document moved; for a count, what it changed in all. */
export const documentValue = (d: StockDocument) =>
  d.kind === "Count" && d.totalValue !== null
    ? d.lines.reduce((sum, l) => sum + (lineValue(l) ?? 0), 0)
    : d.totalValue;
