// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import { NewDebitNote } from "../payables";
import { CreditInvoice, CreditNote, CustomerRefund, CustomerRefunds, Invoice } from "../receivables";

const open = vi.fn();
const close = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "i1" }, setTitle: () => {}, setUnsaved: () => {}, close }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const approval = {
  status: "Approved",
  createdBy: "bob",
  createdAt: "2026-12-01T08:00:00Z",
  verifiedBy: "ann",
  verifiedAt: null,
  verifierRemarks: null,
  changedAt: "2026-12-01T08:00:00Z",
};
const line = {
  lineNo: 1,
  description: "Days",
  quantity: 2,
  unitPrice: 1000,
  taxCode: null,
  net: 2000,
  tax: 0,
};
const totals = { netTotal: 2000, taxTotal: 0, grossTotal: 2000, exchangeRate: 1, currencyCode: "KES" };
const invoice = {
  ...approval,
  ...totals,
  id: "i1",
  number: "INV-000001",
  customerCode: "C1",
  invoiceDate: "2026-12-01",
  dueDate: "2026-12-31",
  reference: null,
  description: "Consulting",
  amountPaid: 1500,
  amountCredited: 300,
  outstanding: 500,
  journalId: "j1",
  lines: [{ ...line, incomeAccountCode: "4000" }],
};
const note = {
  ...approval,
  ...totals,
  id: "i1",
  number: "CN-000001",
  partyCode: "C1",
  date: "2026-12-05",
  documentId: "i7",
  documentNumber: "INV-000007",
  partyNumber: null,
  description: "Returned",
  available: 700,
  journalId: "j2",
  lines: [{ ...line, accountCode: "4000" }],
};
const credit = {
  kind: "Note",
  id: "n1",
  number: "CN-000001",
  partyCode: "C1",
  date: "2026-12-05",
  currencyCode: "KES",
  amount: 2000,
  available: 700,
};
const refund = {
  ...approval,
  id: "i1",
  number: "RFC-000001",
  partyCode: "C1",
  sourceKind: "Note",
  sourceId: "n1",
  sourceNumber: "CN-000001",
  date: "2026-12-06",
  currencyCode: "KES",
  amount: 100,
  bankAccountCode: "1010",
  reference: "EFT",
  exchangeRate: null,
  journalId: null,
  status: "Pending",
};
const lists = {
  "GET /api/v1/ledger/accounts": [
    { id: "a1", code: "1010", name: "Bank", type: "Asset", isActive: true },
    { id: "a2", code: "4000", name: "Sales", type: "Income", isActive: true },
    { id: "a3", code: "6200", name: "Electricity", type: "Expense", isActive: true },
  ],
  "GET /api/v1/ledger/tax-codes": [],
  "GET /api/v1/ledger/currencies": [{ code: "KES", name: "Kenya shilling", isBase: true, isActive: true }],
  "GET /api/v1/ledger/ar/customers": [{ code: "C1", name: "Acme Ltd", currencyCode: "KES", isActive: true }],
  "GET /api/v1/ledger/ar/invoices": [invoice],
  "GET /api/v1/ledger/ar/invoices/i1": invoice,
  "GET /api/v1/ledger/ar/credits": [credit],
  "GET /api/v1/ledger/ar/credits/uses": [],
  "GET /api/v1/ledger/ar/refunds": [refund],
  "GET /api/v1/ledger/ar/refunds/i1": refund,
  "GET /api/v1/ledger/ar/credit-notes/i1": note,
};

beforeEach(() => {
  permissions = ["fin.ar.edit", "fin.ap.edit"];
  open.mockReset();
});

it("credits an invoice: its lines are filled in, to be changed to what is taken back", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    "POST /api/v1/ledger/ar/credit-notes": { ...note, id: "n9", status: "Pending", journalId: null },
  });
  const page = show(<Invoice />);
  await user.click(await screen.findByRole("button", { name: "Credit this invoice" }));
  expect(open).toHaveBeenCalledWith("/ledger/receivables/invoices/i1/credit");
  page.unmount();

  show(<CreditInvoice />);
  expect(await screen.findByText("1,700.00 of INV-000001 can still be credited.")).toBeVisible();
  const quantity = screen.getByLabelText(/Quantity/);
  expect(quantity).toHaveValue("2");
  await user.clear(quantity);
  await user.type(quantity, "1");
  await user.type(screen.getByLabelText(/^Reason/), "One day not worked");
  await user.click(screen.getByRole("button", { name: "Save credit note" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/ledger/receivables/credit-notes/n9"));
  expect(close).toHaveBeenCalledOnce(); // or it would invite a second one
  expect(sent("POST /api/v1/ledger/ar/credit-notes")).toMatchObject({
    partyCode: "C1",
    documentId: "i1",
    description: "One day not worked",
    lines: [{ description: "Days", accountCode: "4000", quantity: 1, unitPrice: 1000, taxCode: null }],
  });
});

it("does not offer to credit an invoice that is not posted or is credited in full", async () => {
  for (const change of [{ journalId: null }, { amountCredited: 2000 }]) {
    answers({ ...lists, "GET /api/v1/ledger/ar/invoices/i1": { ...invoice, ...change } });
    const page = show(<Invoice />);
    await screen.findByRole("heading", { name: /INV-000001/ });
    expect(screen.queryByRole("button", { name: "Credit this invoice" })).toBeNull();
    page.unmount();
  }
});

it("uses what is left of a note for an unpaid invoice, never more than is left", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/ar/credits/use": { ...credit, available: 200 } });
  show(<CreditNote />);
  await user.click(await screen.findByRole("button", { name: "Use credit" }));
  const dialog = await screen.findByRole("dialog");
  const save = within(dialog).getByRole("button", { name: "Use credit" });
  expect(save).toBeDisabled();
  const amount = await within(dialog).findByLabelText(/INV-000001/);
  await user.type(amount, "701");
  expect(save).toBeDisabled();
  await user.clear(amount);
  await user.type(amount, "500");
  await user.click(save);
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(calls()).toContain("GET /api/v1/ledger/ar/invoices?customer=C1&openOnly=true");
  expect(sent("POST /api/v1/ledger/ar/credits/use")).toMatchObject({
    kind: "Note",
    sourceId: "i1",
    allocations: [{ documentId: "i1", amount: 500 }],
  });
});

it("refunds credit from the list; the amount starts as all that is left", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/ar/refunds": { ...refund, id: "r9" } });
  show(<CustomerRefunds />);
  await user.click((await screen.findAllByRole("button", { name: "Refund" }))[0] as HTMLElement);
  const dialog = await screen.findByRole("dialog");
  const amount = within(dialog).getByLabelText(/^Amount \(KES\)/);
  expect(amount).toHaveValue("700.00");
  await user.clear(amount);
  await user.type(amount, "701");
  expect(within(dialog).getByText("Only 700.00 is left.")).toBeVisible();
  await user.clear(amount);
  await user.type(amount, "250");
  await pick(user, within(dialog).getByRole("combobox", { name: /Paid from/ }), "bank");
  await user.click(within(dialog).getByRole("button", { name: "Save refund" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/ledger/receivables/refunds/r9"));
  expect(sent("POST /api/v1/ledger/ar/refunds")).toMatchObject({
    kind: "Note",
    sourceId: "n1",
    amount: 250,
    bankAccountCode: "1010",
    reference: null,
  });
});

it("corrects a refund that waits", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "PUT /api/v1/ledger/ar/refunds/i1": { ...refund, amount: 90 } });
  show(<CustomerRefund />);
  await user.click(await screen.findByRole("button", { name: "Correct" }));
  const dialog = await screen.findByRole("dialog");
  const amount = within(dialog).getByLabelText(/^Amount \(KES\)/);
  expect(amount).toHaveValue("100.00");
  await user.clear(amount);
  await user.type(amount, "90");
  await user.click(within(dialog).getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent("PUT /api/v1/ledger/ar/refunds/i1")).toMatchObject({
    sourceId: "n1",
    amount: 90,
    reference: "EFT",
  });
});

it("enters a debit note without a bill, with the supplier's own number", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    "GET /api/v1/ledger/ap/suppliers": [
      { code: "S1", name: "Kenya Power", currencyCode: "KES", isActive: true },
    ],
    "GET /api/v1/ledger/ap/bills": [],
    "POST /api/v1/ledger/ap/debit-notes": { ...note, id: "d9", partyCode: "S1", status: "Pending" },
  });
  show(<NewDebitNote />);
  await pick(user, await screen.findByRole("combobox", { name: /Supplier/ }), "power");
  await user.type(screen.getByLabelText(/^Reason/), "Overcharged");
  await user.type(screen.getByLabelText(/Supplier's credit note number/), "KP-CN-4");
  await user.type(screen.getByLabelText(/^Item/), "November");
  await pick(user, screen.getByRole("combobox", { name: /Account/ }), "elec");
  await user.type(screen.getByLabelText(/Unit price/), "80");
  await user.click(screen.getByRole("button", { name: "Save debit note" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/ledger/payables/debit-notes/d9"));
  expect(sent("POST /api/v1/ledger/ap/debit-notes")).toMatchObject({
    partyCode: "S1",
    documentId: null,
    partyNumber: "KP-CN-4",
    lines: [{ accountCode: "6200", unitPrice: 80 }],
  });
});
