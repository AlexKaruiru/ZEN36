import type { GoodsReceipt, PurchaseOrder } from "@/lib/api/procurement/purchasing";
import { batchText } from "@/lib/batches";
import { markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { msg } from "@/lib/i18n/msg";

/** The order to send to the supplier. Prices are before tax, as they are kept. */
export const orderPaper = (o: PurchaseOrder): Doc => ({
  title: msg("po.one"),
  number: o.number,
  mark: markOf(o),
  facts: [
    { label: msg("ap.party"), value: `${o.supplierName} (${o.supplierCode})` },
    { label: msg("order.date"), value: o.orderDate },
    { label: msg("po.expected"), value: o.expectedDate },
    { label: msg("ledger.journal.reference"), value: o.reference },
    { label: msg("doc.currency"), value: o.currencyCode },
  ],
  tables: [
    {
      columns: [
        { label: msg("ledger.col.code") },
        { label: msg("doc.line") },
        { label: msg("doc.quantity"), kind: "number" },
        { label: msg("doc.unitPrice"), kind: "money" },
        { label: msg("doc.taxCode") },
        { label: msg("doc.net"), kind: "money" },
      ],
      rows: o.lines.map((l) => ({
        cells: [l.itemCode, l.description, l.quantity, l.unitPrice, l.taxCode, l.net],
      })),
    },
  ],
  sums: [{ label: `${msg("order.beforeTax")} ${o.currencyCode}`, value: o.netTotal, strong: true }],
  notes: [o.notes],
  sign: [msg("file.approvedBy")],
});

/** What came in, to be signed: quantities only, no prices. */
export const receiptPaper = (d: GoodsReceipt, supplier?: string): Doc => ({
  title: msg("file.goodsReceipt"),
  number: d.number,
  mark: markOf(d),
  facts: [
    { label: msg("ap.party"), value: supplier },
    { label: msg("po.one"), value: d.orderNumber },
    { label: msg("grn.date"), value: d.date },
    { label: msg("stock.warehouse"), value: d.warehouseCode },
  ],
  tables: [
    {
      columns: [
        { label: msg("ledger.col.code") },
        { label: msg("doc.line") },
        { label: msg("po.received"), kind: "number" },
      ],
      rows: d.lines.map((l) => ({
        cells: [l.itemCode, [l.description, ...l.batches.map(batchText)].join("\n"), l.quantity],
      })),
    },
  ],
  notes: [d.notes],
  sign: [msg("file.deliveredBy"), msg("file.receivedBy")],
});
