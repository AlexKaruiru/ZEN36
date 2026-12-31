import type { SalesQuote } from "@/lib/api/sales/quotes";
import type { Delivery, SalesOrder } from "@/lib/api/sales/selling";
import { markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { msg } from "@/lib/i18n/msg";

/** The lines with their prices; the discount only when there is one. */
function priced(lines: (SalesOrder | SalesQuote)["lines"]): Doc["tables"] {
  const discounts = lines.some((l) => l.discountPercent > 0);
  return [
    {
      columns: [
        { label: msg("ledger.col.code") },
        { label: msg("doc.line") },
        { label: msg("doc.quantity"), kind: "number" },
        { label: msg("doc.unitPrice"), kind: "money" },
        ...(discounts ? [{ label: msg("doc.discount"), kind: "number" as const }] : []),
        { label: msg("doc.taxCode") },
        { label: msg("doc.net"), kind: "money" },
      ],
      rows: lines.map((l) => ({
        cells: [
          l.itemCode,
          l.offerName ? `${l.description} (${msg("price.withOffer", { name: l.offerName })})` : l.description,
          l.quantity,
          l.basePrice,
          ...(discounts ? [l.discountPercent || null] : []),
          l.taxCode,
          l.net,
        ],
      })),
    },
  ];
}

/** The offer as the customer gets it, with the tax of the day it was made. */
export const quotePaper = (q: SalesQuote): Doc => ({
  title: msg("quote.one"),
  number: q.number,
  mark: markOf(q),
  facts: [
    { label: msg("quote.for"), value: q.customerName },
    { label: msg("quote.date"), value: q.quoteDate },
    { label: msg("quote.validUntil"), value: q.validUntil },
    { label: msg("ledger.journal.reference"), value: q.reference },
    { label: msg("doc.currency"), value: q.currencyCode },
  ],
  tables: priced(q.lines),
  sums: [
    { label: msg("doc.net"), value: q.netTotal },
    { label: msg("doc.tax"), value: q.taxTotal },
    { label: `${msg("ledger.col.total")} ${q.currencyCode}`, value: q.netTotal + q.taxTotal, strong: true },
  ],
  notes: [q.notes],
  sign: [msg("quote.acceptedBy")],
});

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
  tables: priced(o.lines),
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
