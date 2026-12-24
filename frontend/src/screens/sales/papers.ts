import type { Delivery, SalesOrder } from "@/lib/api/sales/selling";
import { markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { msg } from "@/lib/i18n/msg";

/** What the customer ordered, to confirm it. Prices are before tax, as they are kept. */
export const orderPaper = (o: SalesOrder): Doc => ({
  title: msg("so.one"),
  number: o.number,
  mark: markOf(o),
  facts: [
    { label: msg("ar.party"), value: `${o.customerName} (${o.customerCode})` },
    { label: msg("order.date"), value: o.orderDate },
    { label: msg("so.expected"), value: o.expectedDate },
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

/** Goes with the goods, to be signed: quantities only, no prices. */
export const deliveryPaper = (d: Delivery, customer?: string): Doc => ({
  title: msg("file.deliveryNote"),
  number: d.number,
  mark: markOf(d),
  facts: [
    { label: msg("ar.party"), value: customer },
    { label: msg("so.one"), value: d.orderNumber },
    { label: msg("dn.date"), value: d.date },
    { label: msg("stock.warehouse"), value: d.warehouseCode },
  ],
  tables: [
    {
      columns: [
        { label: msg("ledger.col.code") },
        { label: msg("doc.line") },
        { label: msg("so.delivered"), kind: "number" },
      ],
      rows: d.lines.map((l) => ({ cells: [l.itemCode, l.description, l.quantity] })),
    },
  ],
  notes: [d.notes],
  sign: [msg("file.deliveredBy"), msg("file.receivedBy")],
});
