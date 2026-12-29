import { expect, it } from "vitest";
import { payables, receivables } from "@/components/ledger/trade";
import type { Party, Refund, Settlement, TradeDocument, TradeNote } from "@/lib/api/ledger/trade";
import { documentPaper, settlementPaper, statementPaper } from "./papers";

const party = { code: "C1", name: "Lakeside", currencyCode: "KES", taxNumber: "P051" } as Party;
const invoice = {
  id: "d1",
  number: "INV-000001",
  partyCode: "C1",
  partyNumber: null,
  date: "2026-12-05",
  dueDate: "2027-01-04",
  currencyCode: "KES",
  reference: null,
  description: "Catering",
  netTotal: 100.1,
  taxTotal: 16.02,
  grossTotal: 116.12,
  amountPaid: 100,
  outstanding: 16.12,
  journalId: "j1",
  status: "Approved",
  createdBy: "ann",
  verifiedBy: "ben",
  lines: [
    {
      lineNo: 1,
      description: "Lunch",
      accountCode: "4000",
      quantity: 1,
      unitPrice: 100.1,
      taxCode: "V16",
      net: 100.1,
      tax: 16.02,
    },
  ],
} as unknown as TradeDocument;
const receipt = {
  id: "s1",
  number: "RCT-000001",
  partyCode: "C1",
  date: "2026-12-05",
  currencyCode: "KES",
  amount: 100,
  unallocated: 0,
  bankAccountCode: "1010",
  reference: "MPESA",
  journalId: "j2",
  status: "Approved",
  createdBy: "ann",
  verifiedBy: "ben",
  allocations: [{ documentId: "d1", amount: 100 }],
} as unknown as Settlement;

it("keeps our accounts and people off a customer's invoice, but not off our copy of a bill", () => {
  const paper = documentPaper(receivables, invoice, party);
  expect(paper.mark).toBeNull();
  expect(JSON.stringify(paper)).not.toMatch(/4000|ann|ben/);
  expect(paper.sums?.map((s) => s.value)).toEqual([100.1, 16.02, 116.12, 100, 16.12]);
  expect(JSON.stringify(documentPaper(payables, invoice, party))).toMatch(/4000.*/);
  expect(documentPaper(receivables, { ...invoice, status: "Pending" }, party).mark).toBe("NOT APPROVED");
  expect(documentPaper(receivables, { ...invoice, status: "Rejected" }, party).mark).toBe("REJECTED");
});

it("says on a receipt what it paid", () => {
  const paper = settlementPaper(receivables, receipt, new Map([["d1", invoice]]), party);
  expect(paper.tables[0]?.rows).toEqual([{ cells: ["INV-000001", "Catering", 100] }]);
  expect(JSON.stringify(paper)).not.toMatch(/1010|ann|ben/);
});

it("runs a statement's balance over what is posted only, invoice before receipt on one day", () => {
  const waiting = { ...invoice, id: "d2", number: "INV-000002", journalId: null };
  const later = { ...invoice, id: "d3", number: "INV-000003", date: "2026-12-06", grossTotal: 0.2 };
  const paper = statementPaper(receivables, party, {
    documents: [later, waiting, invoice],
    settlements: [receipt],
    notes: [],
    refunds: [],
  });
  expect(paper.tables[0]?.rows.map((r) => [r.cells[1], r.cells[5]])).toEqual([
    ["INV-000001", 116.12],
    ["RCT-000001", 16.12],
    ["INV-000003", 16.32],
  ]);
  expect(paper.sums?.[0]?.value).toBe(16.32);
});

it("says how to pay only on what a customer still has to pay", () => {
  const of = (side: typeof receivables, change: object) =>
    documentPaper(side, { ...invoice, status: "Approved", outstanding: 100, ...change } as TradeDocument)
      .toPay;
  expect(of(receivables, {})).toBe(true);
  expect(of(receivables, { outstanding: 0 })).toBe(false);
  expect(of(receivables, { status: "Pending" })).toBe(false);
  expect(of(payables, {})).toBe(false);
});

it("takes credit notes off a statement and adds back what was refunded, posted ones only", () => {
  const note = {
    number: "CN-000001",
    date: "2026-12-07",
    description: "Returned",
    grossTotal: 50,
    journalId: "j3",
  } as TradeNote;
  const refund = { number: "RFC-000001", date: "2026-12-07", amount: 33.88, journalId: "j4" } as Refund;
  const paper = statementPaper(receivables, party, {
    documents: [invoice],
    settlements: [receipt],
    notes: [note, { ...note, number: "CN-000002", journalId: null }],
    refunds: [refund, { ...refund, number: "RFC-000002", journalId: null }],
  });
  expect(paper.tables[0]?.rows.map((r) => [r.cells[1], r.cells[5]])).toEqual([
    ["INV-000001", 116.12],
    ["RCT-000001", 16.12],
    ["CN-000001", -33.88],
    ["RFC-000001", 0],
  ]);
});
