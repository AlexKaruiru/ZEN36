import type { Sale, Shift } from "@/lib/api/pos/pos";
import type { Doc } from "@/lib/documents/document";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const discountOf = (sale: Sale) => sale.lines.reduce((sum, l) => sum + l.discount, 0);

/** The customer's slip, for a roll of 80 mm. */
export const salePaper = (sale: Sale): Doc => ({
  title: msg("sale.receipt"),
  number: sale.number,
  slip: true,
  mark: sale.status === "Voided" ? msg("file.voided") : null,
  facts: [
    { label: msg("sale.soldAt"), value: formatDateTime(sale.soldAt) },
    { label: msg("sale.soldBy"), value: sale.createdBy },
    { label: msg("sale.customer"), value: sale.customerName },
  ],
  tables: [
    {
      columns: [
        { label: msg("doc.line") },
        { label: msg("doc.quantity"), kind: "number" },
        { label: msg("doc.unitPrice"), kind: "money" },
        { label: msg("doc.amount"), kind: "money" },
      ],
      rows: sale.lines.flatMap((l) => [
        { cells: [l.description, l.quantity, l.unitPrice, l.gross + l.discount] },
        ...(l.discount > 0 ? [{ cells: [l.offerName ?? "", null, null, -l.discount] }] : []),
      ]),
    },
  ],
  sums: [
    { label: msg("ledger.col.total"), value: sale.total, strong: true },
    { label: msg("sale.taxIncluded"), value: sale.lines.reduce((sum, l) => sum + l.tax, 0) },
    ...(discountOf(sale) > 0 ? [{ label: msg("sale.saved"), value: discountOf(sale) }] : []),
    ...sale.payments.map((p) => ({
      label: [p.methodCode, p.reference].filter(Boolean).join(" "),
      value: p.amount,
    })),
    { label: msg("sale.change"), value: sale.change },
  ],
});

/** What a cashier took and handed over, to sign. */
export const shiftPaper = (shift: Shift): Doc => ({
  title: msg("file.shift"),
  number: shift.number,
  facts: [
    { label: msg("till.one"), value: shift.tillCode },
    { label: msg("shift.cashier"), value: shift.cashier },
    { label: msg("shift.openedAt"), value: formatDateTime(shift.openedAt) },
    { label: msg("shift.closedAt"), value: shift.closedAt && formatDateTime(shift.closedAt) },
    { label: msg("shift.count"), value: shift.salesCount },
    { label: msg("shift.voidedCount"), value: shift.voidedCount },
  ],
  tables: [
    {
      columns: [{ label: msg("shift.paidBy") }, { label: msg("doc.amount"), kind: "money" }],
      rows: [
        { cells: [msg("shift.cashTaken"), shift.cashTaken] },
        // Cash is there already, less the change.
        ...shift.payments.filter((p) => p.kind !== "Cash").map((p) => ({ cells: [p.methodCode, p.amount] })),
      ],
      total: [msg("shift.gross"), shift.grossSales],
    },
  ],
  sums: (
    [
      [msg("shift.float"), shift.openingFloat],
      [msg("shift.cashIn"), shift.cashIn || null],
      [msg("shift.cashOut"), shift.cashOut ? -shift.cashOut : null],
      [msg("shift.cashTaken"), shift.expectedCash === null ? null : shift.cashTaken],
      [msg("shift.expected"), shift.expectedCash],
      [msg("shift.counted"), shift.countedCash],
      [msg("shift.difference"), shift.variance],
    ] as const
  ).flatMap(([label, value]) => (typeof value === "number" ? [{ label, value }] : [])),
  notes: [shift.closeNote],
  sign: [msg("shift.cashier"), msg("file.receivedBy")],
});
