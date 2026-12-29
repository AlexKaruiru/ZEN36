import type { Side } from "@/components/ledger/trade";
import type { Party, Refund, Settlement, TradeDocument, TradeNote } from "@/lib/api/ledger/trade";
import { approvalLines, markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** Names and accounts of the ledger stay off what a customer gets. */
const partyFacts = (side: Side, code: string, party?: Party) => [
  { label: msg(`${side.key}.party`), value: party ? `${party.name} (${code})` : code },
  { label: msg("party.taxNumber"), value: party?.taxNumber },
];

/** The invoice for the customer; for a supplier's bill, our own copy of what was entered. */
export function documentPaper(side: Side, d: TradeDocument, party?: Party): Doc {
  const bill = side.key === "ap";
  return {
    title: msg(bill ? "file.bill" : "ar.document"),
    number: d.number,
    mark: markOf(d),
    toPay: !bill && d.status === "Approved" && d.outstanding > 0,
    facts: [
      ...partyFacts(side, d.partyCode, party),
      { label: msg("doc.partyNumber"), value: d.partyNumber },
      { label: msg("ledger.journal.date"), value: d.date },
      { label: msg("doc.due"), value: d.dueDate },
      { label: msg("ledger.journal.reference"), value: d.reference },
      { label: msg("doc.currency"), value: d.currencyCode },
      ...(bill ? approvalLines(d) : []),
    ],
    tables: [
      {
        columns: [
          { label: msg("doc.line") },
          ...(bill ? [{ label: msg("ledger.col.account") }] : []),
          { label: msg("doc.quantity"), kind: "number" },
          { label: msg("doc.unitPrice"), kind: "money" },
          { label: msg("doc.taxCode") },
          { label: msg("doc.tax"), kind: "money" },
          { label: msg("doc.net"), kind: "money" },
        ],
        rows: d.lines.map((l) => ({
          cells: [
            l.description,
            ...(bill ? [l.accountCode] : []),
            l.quantity,
            l.unitPrice,
            l.taxCode,
            l.tax,
            l.net,
          ],
        })),
      },
    ],
    sums: [
      { label: msg("doc.net"), value: d.netTotal },
      { label: msg("doc.tax"), value: d.taxTotal },
      { label: `${msg("ledger.col.total")} ${d.currencyCode}`, value: d.grossTotal, strong: true },
      ...(d.journalId && d.amountPaid > 0
        ? [
            { label: msg(d.amountCredited > 0 ? "file.paidOrCredited" : "file.paid"), value: d.amountPaid },
            { label: msg("doc.outstanding"), value: d.outstanding, strong: true },
          ]
        : []),
    ],
    notes: [d.description],
  };
}

/** A receipt for the customer, or the voucher of a payment to a supplier. */
export function settlementPaper(
  side: Side,
  s: Settlement,
  documents: ReadonlyMap<string, TradeDocument>,
  party?: Party,
): Doc {
  const payment = side.key === "ap";
  return {
    title: msg(payment ? "file.payment" : "file.receipt"),
    number: s.number,
    mark: markOf(s),
    facts: [
      ...partyFacts(side, s.partyCode, party),
      { label: msg("ledger.journal.date"), value: s.date },
      { label: msg("ledger.journal.reference"), value: s.reference },
      ...(payment ? [{ label: msg("ap.bank"), value: s.bankAccountCode }, ...approvalLines(s)] : []),
    ],
    tables: s.allocations.length
      ? [
          {
            title: msg(`${side.key}.settledDocuments`),
            columns: [
              { label: msg(`${side.key}.document`) },
              { label: msg("ledger.journal.description") },
              { label: msg("doc.amount"), kind: "money" },
            ],
            rows: s.allocations.map((a) => {
              const d = documents.get(a.documentId);
              return { cells: [d?.number, d?.description, a.amount] };
            }),
          },
        ]
      : [],
    sums: [
      ...(s.unallocated > 0 ? [{ label: msg("doc.unallocated"), value: s.unallocated }] : []),
      { label: `${msg("doc.amount")} ${s.currencyCode}`, value: s.amount, strong: true },
    ],
    sign: payment ? [msg("file.approvedBy"), msg("file.receivedBy")] : undefined,
  };
}

/** The credit note for the customer, or the debit note for the supplier. */
export function notePaper(side: Side, n: TradeNote, party?: Party): Doc {
  return {
    title: msg(`${side.key}.note`),
    number: n.number,
    mark: markOf(n),
    facts: [
      ...partyFacts(side, n.partyCode, party),
      { label: msg(`${side.key}.forDocument`), value: n.documentNumber },
      { label: msg("ap.partyNoteNumber"), value: n.partyNumber },
      { label: msg("ledger.journal.date"), value: n.date },
      { label: msg("doc.currency"), value: n.currencyCode },
    ],
    tables: [
      {
        columns: [
          { label: msg("doc.line") },
          { label: msg("doc.quantity"), kind: "number" },
          { label: msg("doc.unitPrice"), kind: "money" },
          { label: msg("doc.taxCode") },
          { label: msg("doc.tax"), kind: "money" },
          { label: msg("doc.net"), kind: "money" },
        ],
        rows: n.lines.map((l) => ({
          cells: [l.description, l.quantity, l.unitPrice, l.taxCode, l.tax, l.net],
        })),
      },
    ],
    sums: [
      { label: msg("doc.net"), value: n.netTotal },
      { label: msg("doc.tax"), value: n.taxTotal },
      { label: `${msg("ledger.col.total")} ${n.currencyCode}`, value: n.grossTotal, strong: true },
    ],
    notes: [n.description],
  };
}

/** The voucher of money paid back to a customer or by a supplier. */
export function refundPaper(side: Side, r: Refund, party?: Party): Doc {
  return {
    title: msg(`${side.key}.refund`),
    number: r.number,
    mark: markOf(r),
    facts: [
      ...partyFacts(side, r.partyCode, party),
      { label: msg("ledger.journal.date"), value: r.date },
      { label: msg("credit.from"), value: r.sourceNumber },
      { label: msg("ledger.journal.reference"), value: r.reference },
      { label: msg(`${side.key}.refundBank`), value: r.bankAccountCode },
      ...approvalLines(r),
    ],
    tables: [],
    sums: [{ label: `${msg("doc.amount")} ${r.currencyCode}`, value: r.amount, strong: true }],
    sign: [msg("file.approvedBy"), msg("file.receivedBy")],
  };
}

/** Everything posted for one customer or supplier with the balance after each. Needs all of it, or the balance is wrong. */
export function statementPaper(
  side: Side,
  party: Party,
  {
    documents,
    settlements,
    notes,
    refunds,
  }: { documents: TradeDocument[]; settlements: Settlement[]; notes: TradeNote[]; refunds: Refund[] },
): Doc {
  const moves = [
    ...documents
      .filter((d) => d.journalId)
      .map((d) => ({
        date: d.date,
        order: 0,
        number: d.number,
        text: d.description,
        charged: d.grossTotal,
        paid: null as number | null,
      })),
    ...settlements
      .filter((s) => s.journalId)
      .map((s) => ({
        date: s.date,
        order: 1,
        number: s.number,
        text: s.reference,
        charged: null as number | null,
        paid: s.amount,
      })),
    ...notes
      .filter((n) => n.journalId)
      .map((n) => ({
        date: n.date,
        order: 1,
        number: n.number,
        text: n.description,
        charged: null as number | null,
        paid: n.grossTotal,
      })),
    // Money back: they owe (or we owe) that much more again.
    ...refunds
      .filter((r) => r.journalId)
      .map((r) => ({
        date: r.date,
        order: 2,
        number: r.number,
        text: `${msg(`${side.key}.refund`)} ${r.reference ?? ""}`.trim(),
        charged: r.amount,
        paid: null as number | null,
      })),
  ].sort((a, b) => a.date.localeCompare(b.date) || a.order - b.order || a.number.localeCompare(b.number));
  let cents = 0; // whole parts of 0.0001, so that adding stays exact
  const parts = (value: number | null) => Math.round((value ?? 0) * 10_000);
  const rows = moves.map((m) => {
    cents += parts(m.charged) - parts(m.paid);
    return { cells: [m.date, m.number, m.text, m.charged, m.paid, cents / 10_000] };
  });
  return {
    title: msg("file.statement"),
    toPay: side.key === "ar" && cents > 0,
    fileName: `${msg("file.statement")} ${party.code} ${today()}`,
    facts: [
      ...partyFacts(side, party.code, party),
      { label: msg("file.statementAsOf"), value: today() },
      { label: msg("doc.currency"), value: party.currencyCode },
    ],
    tables: [
      {
        columns: [
          { label: msg("ledger.journal.date"), kind: "date" },
          { label: msg("ledger.col.number") },
          { label: msg("ledger.journal.description") },
          { label: msg("file.charged"), kind: "money" },
          { label: msg("file.paid"), kind: "money" },
          { label: msg("file.balance"), kind: "money" },
        ],
        rows,
      },
    ],
    sums: [{ label: `${msg("file.balance")} ${party.currencyCode}`, value: cents / 10_000, strong: true }],
  };
}
