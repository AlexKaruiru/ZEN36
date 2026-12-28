// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import { Bill, NewBill, NewPayment, Suppliers } from "../payables";
import { CorrectInvoice, Customers, Invoice, NewInvoice, NewReceipt } from "../receivables";

const open = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({
    params: { id: "i1", code: "C1" },
    setTitle: () => {},
    setUnsaved: () => {},
    close: () => {},
  }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const customer = {
  id: "c1",
  code: "C1",
  name: "Acme Ltd",
  currencyCode: "KES",
  receivableAccountCode: "1100",
  paymentTermsDays: 30,
  creditLimit: null,
  taxNumber: null,
  isActive: true,
};
const invoice = {
  id: "i1",
  number: "INV-000001",
  customerCode: "C1",
  invoiceDate: "2026-12-01",
  dueDate: "2026-12-31",
  currencyCode: "KES",
  reference: null,
  description: "Consulting",
  netTotal: 2000,
  taxTotal: 320,
  grossTotal: 2320,
  amountPaid: 0,
  outstanding: 2320,
  exchangeRate: null,
  rateDate: null,
  journalId: null as string | null,
  status: "Pending",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "bob",
  createdAt: "2026-12-01T08:00:00Z",
  lines: [
    {
      lineNo: 1,
      description: "Days",
      incomeAccountCode: "4000",
      quantity: 2,
      unitPrice: 1000,
      taxCode: "V16",
      net: 2000,
      tax: 320,
    },
  ],
};
const lists = {
  "GET /api/v1/ledger/accounts": [
    { id: "a1", code: "1010", name: "Bank", type: "Asset", isActive: true },
    { id: "a2", code: "1100", name: "Trade receivables", type: "Asset", isActive: true },
    { id: "a3", code: "4000", name: "Sales", type: "Income", isActive: true },
  ],
  "GET /api/v1/ledger/tax-codes": [
    {
      code: "V16",
      name: "VAT",
      rate: 16,
      outputAccountCode: "2200",
      inputAccountCode: "1300",
      isActive: true,
      status: "Approved",
    },
    {
      code: "NEW",
      name: "Not approved",
      rate: 8,
      outputAccountCode: "2200",
      inputAccountCode: null,
      isActive: true,
      status: "Pending",
    },
  ],
  "GET /api/v1/ledger/currencies": [{ code: "KES", name: "Kenya shilling", isBase: true, isActive: true }],
  "GET /api/v1/ledger/ar/customers": [customer],
  "GET /api/v1/ledger/ar/invoices": [invoice],
};

beforeEach(() => {
  permissions = [];
  open.mockReset();
});

it("adds a customer in the base currency; a refusal keeps what was typed", async () => {
  const user = userEvent.setup();
  permissions = ["fin.ar.edit"];
  let refuse = true;
  answers({
    ...lists,
    "POST /api/v1/ledger/ar/customers": () =>
      refuse
        ? { status: 409, code: "ledger.customer_exists", detail: "Customer C2 exists." }
        : { ...customer, code: "C2" },
  });
  show(<Customers />);
  await user.click(await screen.findByRole("button", { name: "New customer" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^Name/), "Beta");
  await user.type(within(dialog).getByLabelText(/^Code/), "c2");
  await pick(user, within(dialog).getByRole("combobox", { name: /Receivable account/ }), "trade");
  await user.click(within(dialog).getByRole("button", { name: "Save customer" }));
  expect(await screen.findByText("Customer C2 exists.")).toBeVisible();
  expect(sent("POST /api/v1/ledger/ar/customers")).toEqual({
    code: "C2",
    name: "Beta",
    currencyCode: "KES",
    receivableAccountCode: "1100",
    paymentTermsDays: 30,
    creditLimit: null,
    taxNumber: null,
    email: null,
  });
  refuse = false;
  await user.click(within(dialog).getByRole("button", { name: "Save customer" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/receivables/customers/C2"));
});

it("enters an invoice: income accounts and approved tax codes only, totals while typing", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/ar/invoices": { ...invoice, id: "i9" } });
  show(<NewInvoice />);
  await pick(user, await screen.findByRole("combobox", { name: /Customer/ }), "acme");
  expect(screen.getByText(/Billed in KES, due/)).toBeVisible();
  await user.type(screen.getByLabelText(/^Description/), "Consulting");
  await user.type(screen.getByLabelText(/^Item/), "Days");

  const account = screen.getByRole("combobox", { name: /Account/ });
  await user.click(account);
  expect(screen.getAllByRole("option").map((o) => o.textContent)).toEqual(
    expect.arrayContaining(["4000 Sales"]),
  );
  expect(screen.queryByText("1010 Bank")).toBeNull();
  await user.keyboard("{Enter}");
  expect(screen.queryByRole("option", { name: "NEW (8%)" })).toBeNull();
  await user.selectOptions(screen.getByLabelText("Tax"), "V16");
  await user.type(screen.getByLabelText(/Unit price/), "1,000.50");
  expect(screen.getByText("1,160.58")).toBeVisible();

  await user.click(screen.getByRole("button", { name: "Save invoice" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/receivables/invoices/i9"));
  expect(sent("POST /api/v1/ledger/ar/invoices").lines).toEqual([
    { description: "Days", incomeAccountCode: "4000", quantity: 1, unitPrice: 1000.5, taxCode: "V16" },
  ]);
  expect(screen.getByRole("combobox", { name: /Customer/ })).toHaveTextContent("Choose a customer"); // ready for the next
});

it("lets a second person approve with remarks, and reject only with a reason", async () => {
  const user = userEvent.setup();
  permissions = ["fin.ar.approve"];
  let current: object = invoice;
  answers({
    ...lists,
    "GET /api/v1/ledger/ar/invoices/i1": () => current,
    "POST /api/v1/ledger/ar/invoices/i1/approve": () => {
      current = { ...invoice, status: "Approved", journalId: "j1", verifiedBy: "ann", verifierRemarks: "ok" };
      return current;
    },
  });
  show(<Invoice />);
  await user.click(await screen.findByRole("button", { name: "Reject" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Reject" }));
  expect(calls().filter((c) => c.startsWith("POST"))).toEqual([]);
  await user.click(screen.getByRole("button", { name: "Cancel" }));

  await user.click(await screen.findByRole("button", { name: "Approve" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText("Remarks"), "ok");
  await user.click(within(dialog).getByRole("button", { name: "Approve" }));
  expect(await screen.findByText("Open journal")).toHaveAttribute("href", "/ledger/journals/j1");
  expect(sent("POST /api/v1/ledger/ar/invoices/i1/approve")).toEqual({ remarks: "ok" });
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("tells whoever entered it that someone else must approve", async () => {
  permissions = ["fin.ar.approve"];
  answers({ ...lists, "GET /api/v1/ledger/ar/invoices/i1": { ...invoice, createdBy: "ANN" } });
  show(<Invoice />);
  expect(await screen.findByText(/someone else must approve/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("spreads a receipt over unpaid invoices and refuses more than was received", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    "POST /api/v1/ledger/ar/receipts": { id: "r1", number: "RCT-000001", status: "Pending", allocations: [] },
  });
  show(<NewReceipt />);
  await pick(user, await screen.findByRole("combobox", { name: /Customer/ }), "C1");
  await pick(user, screen.getByRole("combobox", { name: /Received into/ }), "bank");
  await user.type(screen.getByLabelText(/^Amount \(KES\)/), "3,000");
  await user.click(await screen.findByRole("button", { name: "Pay oldest first" }));
  const part = screen.getByLabelText("Amount for INV-000001");
  expect(part).toHaveValue("2320.00");
  expect(screen.getByRole("status")).toHaveTextContent("680.00 stays as credit");

  await user.clear(part);
  await user.type(part, "3001");
  expect(screen.getByRole("button", { name: "Save receipt" })).toBeDisabled();
  await user.clear(part);
  await user.type(part, "1000");
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/receivables/receipts/r1"));
  expect(calls()).toContain("GET /api/v1/ledger/ar/invoices?customer=C1&openOnly=true");
  expect(sent("POST /api/v1/ledger/ar/receipts")).toMatchObject({
    amount: 3000,
    bankAccountCode: "1010",
    allocations: [{ invoiceId: "i1", amount: 1000 }],
  });
});

// Payables run on the same screens: here only what differs.
const supplier = {
  ...customer,
  receivableAccountCode: undefined,
  creditLimit: undefined,
  code: "S1",
  name: "Power Co",
  payableAccountCode: "2100",
};
const bill = {
  ...invoice,
  id: "i1",
  number: "BILL-000001",
  supplierCode: "S1",
  supplierInvoiceNumber: "KP-77",
  billDate: "2026-12-01",
  lines: [{ ...invoice.lines[0], expenseAccountCode: "6200" }],
};
const payableLists = {
  ...lists,
  "GET /api/v1/ledger/accounts": [
    ...lists["GET /api/v1/ledger/accounts"],
    { id: "a4", code: "2100", name: "Trade payables", type: "Liability", isActive: true },
    { id: "a5", code: "6200", name: "Electricity", type: "Expense", isActive: true },
  ],
  "GET /api/v1/ledger/ap/suppliers": [supplier],
  "GET /api/v1/ledger/ap/bills": [bill],
};

it("adds a supplier on a liability account, without a credit limit", async () => {
  const user = userEvent.setup();
  permissions = ["fin.ap.edit"];
  answers({ ...payableLists, "POST /api/v1/ledger/ap/suppliers": { ...supplier, code: "S2" } });
  show(<Suppliers />);
  await user.click(await screen.findByRole("button", { name: "New supplier" }));
  const dialog = await screen.findByRole("dialog");
  expect(within(dialog).queryByLabelText("Credit limit")).toBeNull();
  await user.type(within(dialog).getByLabelText(/^Name/), "Water Co");
  await user.type(within(dialog).getByLabelText(/^Code/), "s2");
  await user.click(within(dialog).getByRole("combobox", { name: /Payable account/ }));
  expect(screen.getAllByRole("option").map((o) => o.textContent)).toEqual(["2100 Trade payables"]);
  await user.keyboard("{Enter}");
  await user.click(within(dialog).getByRole("button", { name: "Save supplier" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/payables/suppliers/S2"));
  expect(sent("POST /api/v1/ledger/ap/suppliers")).toEqual({
    code: "S2",
    name: "Water Co",
    currencyCode: "KES",
    payableAccountCode: "2100",
    paymentTermsDays: 30,
    taxNumber: null,
    email: null,
  });
});

it("enters a bill with the supplier's own number; a number used before is refused", async () => {
  const user = userEvent.setup();
  let refuse = true;
  answers({
    ...payableLists,
    "POST /api/v1/ledger/ap/bills": () =>
      refuse
        ? { status: 409, code: "ledger.bill_exists", detail: "KP-77 is already booked." }
        : { ...bill, id: "i9" },
  });
  show(<NewBill />);
  await pick(user, await screen.findByRole("combobox", { name: /Supplier/ }), "power");
  await user.type(screen.getByLabelText(/Supplier's invoice number/), "KP-77");
  await user.type(screen.getByLabelText(/^Description/), "Power");
  await user.type(screen.getByLabelText(/^Item/), "December");
  await pick(user, screen.getByRole("combobox", { name: /Account/ }), "elec");
  await user.type(screen.getByLabelText(/Unit price/), "900");
  await user.click(screen.getByRole("button", { name: "Save bill" }));
  expect(await screen.findByText("KP-77 is already booked.")).toBeVisible();
  refuse = false;
  await user.click(screen.getByRole("button", { name: "Save bill" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/payables/bills/i9"));
  expect(sent("POST /api/v1/ledger/ap/bills")).toMatchObject({
    supplierCode: "S1",
    supplierInvoiceNumber: "KP-77",
    lines: [
      { description: "December", expenseAccountCode: "6200", quantity: 1, unitPrice: 900, taxCode: null },
    ],
  });
});

it("asks for the payables permission to approve a bill, not the receivables one", async () => {
  permissions = ["fin.ar.approve"];
  answers({ ...payableLists, "GET /api/v1/ledger/ap/bills/i1": bill });
  show(<Bill />);
  expect(await screen.findByText("KP-77")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("pays bills from a bank account", async () => {
  const user = userEvent.setup();
  answers({
    ...payableLists,
    "POST /api/v1/ledger/ap/payments": { id: "p1", number: "PAY-000001", status: "Pending", allocations: [] },
  });
  show(<NewPayment />);
  await pick(user, await screen.findByRole("combobox", { name: /Supplier/ }), "power");
  await pick(user, screen.getByRole("combobox", { name: /Paid from/ }), "bank");
  await user.type(screen.getByLabelText(/^Amount \(KES\)/), "2500");
  await user.click(await screen.findByRole("button", { name: "Pay oldest first" }));
  expect(screen.getByRole("status")).toHaveTextContent("180.00 stays with the supplier");
  await user.click(screen.getByRole("button", { name: "Save payment" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/payables/payments/p1"));
  expect(calls()).toContain("GET /api/v1/ledger/ap/bills?supplier=S1&openOnly=true");
  expect(sent("POST /api/v1/ledger/ap/payments")).toMatchObject({
    supplierCode: "S1",
    amount: 2500,
    allocations: [{ billId: "i1", amount: 2320 }],
  });
});

it("corrects an invoice that waits, but not one another module made", async () => {
  const user = userEvent.setup();
  permissions = ["fin.ar.edit"];
  const path = "/api/v1/ledger/ar/invoices/i1";
  answers({ ...lists, [`GET ${path}`]: { ...invoice, sourceModule: "school" } });
  const fees = show(<Invoice />);
  await screen.findByRole("heading", { name: /INV-000001/ });
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
  fees.unmount();

  answers({ ...lists, [`GET ${path}`]: { ...invoice, sourceModule: null }, [`PUT ${path}`]: invoice });
  const page = show(<Invoice />);
  await user.click(await screen.findByRole("button", { name: "Correct" }));
  expect(open).toHaveBeenLastCalledWith("/ledger/receivables/invoices/i1/correct");
  page.unmount();
  show(<CorrectInvoice />);
  const price = await screen.findByLabelText(/Unit price/);
  expect(price).toHaveValue("1000");
  await user.clear(price);
  await user.type(price, "900");
  await user.click(screen.getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/ledger/receivables/invoices/i1"));
  expect(sent(`PUT ${path}`)).toMatchObject({
    customerCode: "C1",
    description: "Consulting",
    lines: [{ description: "Days", incomeAccountCode: "4000", quantity: 2, unitPrice: 900, taxCode: "V16" }],
  });
});
