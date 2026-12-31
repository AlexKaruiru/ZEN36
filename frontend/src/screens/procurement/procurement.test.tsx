// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { PurchaseOrder } from "@/lib/api/procurement/purchasing";
import { fakeBackend, pick, show } from "@/test/harness";
import NewSupplierInvoiceScreen from "./invoice-new";
import LandedCostScreen from "./landed-cost";
import NewLandedCostScreen from "./landed-cost-new";
import OrderScreen from "./order";
import NewOrderScreen, { CorrectOrderScreen } from "./order-new";
import ReceiptScreen from "./receipt";
import NewReceiptScreen from "./receipt-new";
import ReturnScreen from "./return";
import NewReturnScreen from "./return-new";
import { canInvoice, canReceive, orderProgress } from "./shared";
import ShipmentScreen from "./shipment";
import NewShipmentScreen, { ChangeShipmentScreen } from "./shipment-form";

const open = vi.fn();
const close = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params, setTitle: () => {}, setUnsaved: () => {}, close }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, sent } = fakeBackend();

const line = {
  lineNo: 1,
  itemCode: "PAPER" as string | null,
  expenseAccountCode: null as string | null,
  description: "Printing paper A4",
  quantity: 100,
  unitPrice: 500,
  taxCode: "V16",
  net: 50000,
  received: 0,
  invoiced: 0,
  returned: 0,
};
const order: PurchaseOrder = {
  id: "o1",
  number: "PO-000001",
  supplierCode: "S1",
  supplierName: "Paper Mills",
  currencyCode: "KES",
  orderDate: "2026-12-01",
  expectedDate: null,
  warehouseCode: "MAIN",
  reference: null,
  notes: null,
  state: "Open",
  netTotal: 50000,
  status: "Approved",
  verifiedBy: "bob",
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
  changedBy: "ann",
  changedAt: "2026-12-01T08:00:00Z",
  lines: [line],
};
const receipt = {
  id: "r1",
  number: "GRN-000001",
  orderId: "o1",
  orderNumber: "PO-000001",
  date: "2026-12-04",
  warehouseCode: "MAIN",
  notes: null,
  stockDocumentNumber: null,
  postedAt: null as string | null,
  postingError: null as string | null,
  status: "Pending",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "bob",
  createdAt: "2026-12-04T08:00:00Z",
  lines: [
    {
      orderLineNo: 1,
      itemCode: "PAPER",
      description: "Printing paper A4",
      quantity: 60,
      unitPrice: 500,
      batches: [{ batch: "B7", expiryDate: "2027-03-31", quantity: 60 }],
    },
  ],
};
const ordersPath = "GET /api/v1/proc/purchase-orders";
const lists = {
  "GET /api/v1/proc/choices": {
    suppliers: [{ code: "S1", name: "Paper Mills", currencyCode: "KES", isActive: true }],
    items: [
      { code: "PAPER", name: "Printing paper A4", isActive: true, tracksBatches: true },
      { code: "OLD", name: "Old paper", isActive: false, tracksBatches: false },
    ],
    warehouses: [{ code: "MAIN", name: "Main store", isActive: true }],
    accounts: [{ code: "6100", name: "Repairs", isActive: true }],
    taxCodes: [{ code: "V16", name: "VAT", rate: 16 }],
  },
  "GET /api/v1/proc/goods-receipts": [],
  "GET /api/v1/proc/supplier-invoices": [],
  "GET /api/v1/proc/returns": [],
};

beforeEach(() => {
  permissions = [];
  params = {};
  open.mockReset();
});

it("tells how far an order is, and what can still be done with it", () => {
  const at = (l: Partial<typeof line>, o: Partial<PurchaseOrder> = {}) => ({
    ...order,
    ...o,
    lines: [{ ...line, ...l }],
  });
  const progress = (o: PurchaseOrder) => orderProgress(o, "2026-12-10");
  expect(progress(order)).toBe("ordered");
  expect(progress(at({ received: 60 }))).toBe("partReceived");
  expect(progress(at({ received: 60 }, { expectedDate: "2026-12-09" }))).toBe("late");
  expect(progress(at({ received: 100 }, { expectedDate: "2026-12-09" }))).toBe("received");
  const early = at({ received: 60 }, { state: "Closed" });
  expect(progress(early)).toBe("closed");
  expect([canReceive(early), canInvoice(early)]).toEqual([false, true]);
  expect(canReceive({ ...order, status: "Pending" })).toBe(false);
});

it("orders a stock item and a service: the warehouse only for stock, the item's name as description", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/proc/purchase-orders": { ...order, status: "Pending" } });
  show(<NewOrderScreen />);
  await pick(user, await screen.findByRole("combobox", { name: /Supplier/ }), "paper");
  expect(screen.queryByRole("combobox", { name: /Receive into/ })).toBeNull();
  await user.click(screen.getByRole("combobox", { name: /Stock item or account/ }));
  await waitFor(() => expect(screen.getByRole("option", { name: /Printing paper/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Old paper|Sales/ })).toBeNull();
  await user.keyboard("printing{Enter}");
  expect(screen.getByRole("textbox", { name: /^Description/ })).toHaveValue("Printing paper A4");
  await pick(user, screen.getByRole("combobox", { name: /Receive into/ }), "main");
  await user.type(screen.getByRole("textbox", { name: /Unit price/ }), "500");
  await user.click(screen.getByRole("button", { name: "Add line" }));
  const second = screen.getAllByRole("combobox", { name: /Stock item or account/ })[1] as HTMLElement;
  await pick(user, second, "repairs");
  await user.type(screen.getAllByRole("textbox", { name: /^Description/ })[1] as HTMLElement, "Shelf repair");
  await user.type(screen.getAllByRole("textbox", { name: /Unit price/ })[1] as HTMLElement, "1,200");
  await user.click(screen.getByRole("button", { name: "Save order" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/purchase-orders/o1"));
  expect(sent("POST /api/v1/proc/purchase-orders")).toMatchObject({
    supplierCode: "S1",
    expectedDate: null,
    warehouseCode: "MAIN",
    lines: [
      { itemCode: "PAPER", expenseAccountCode: null, description: "Printing paper A4", unitPrice: 500 },
      { itemCode: null, expenseAccountCode: "6100", description: "Shelf repair", unitPrice: 1200 },
    ],
  });
});

it("cancels an order without receipts, closes one with; approving is for someone else", async () => {
  const user = userEvent.setup();
  permissions = ["proc.orders.edit", "proc.receipts.edit", "proc.invoices.match", "proc.orders.approve"];
  params = { id: "o1" };
  let now: PurchaseOrder = order;
  answers({
    ...lists,
    "GET /api/v1/proc/purchase-orders/o1": () => now,
    "POST /api/v1/proc/purchase-orders/o1/cancel": () => {
      now = { ...order, state: "Cancelled" };
      return now;
    },
  });
  const first = show(<OrderScreen />);
  expect(await screen.findByRole("button", { name: "Receive goods" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Enter supplier invoice" })).toBeNull(); // nothing came in
  await user.click(screen.getByRole("button", { name: "Cancel order" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Cancel order" }));
  expect(await screen.findByText("Cancelled")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Receive goods" })).toBeNull();
  first.unmount();

  now = { ...order, lines: [{ ...line, received: 60 }] };
  const second = show(<OrderScreen />);
  expect(await screen.findByRole("button", { name: "Close order" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Enter supplier invoice" })).toBeVisible();
  second.unmount();

  now = { ...order, status: "Pending" };
  show(<OrderScreen />);
  expect(await screen.findByText(/You entered or corrected this/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("receives what is left of an order, less when less came; a refusal keeps what was typed", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  let refuse = true;
  answers({
    ...lists,
    [ordersPath]: [
      {
        ...order,
        lines: [
          { ...line, received: 40 },
          { ...line, lineNo: 2, description: "Pens" },
        ],
      },
    ],
    "POST /api/v1/proc/goods-receipts": () =>
      refuse
        ? { status: 409, code: "proc.receipt_open", detail: "Finish the other receipt first." }
        : receipt,
  });
  show(<NewReceiptScreen />);
  const paper = await screen.findByRole("textbox", { name: /^Received now: Printing paper/ });
  expect(paper).toHaveValue("60");
  await user.clear(paper);
  await user.type(paper, "25.5");
  await user.type(await screen.findByRole("textbox", { name: /^Batch number: Printing/ }), "b7");
  await user.type(screen.getByLabelText(/^Expiry date: Printing/), "2027-03-31");
  await user.clear(screen.getByRole("textbox", { name: /^Received now: Pens/ })); // did not come
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  expect(await screen.findByText("Finish the other receipt first.")).toBeVisible();
  expect(paper).toHaveValue("25.5");
  refuse = false;
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/goods-receipts/r1"));
  expect(sent("POST /api/v1/proc/goods-receipts")).toMatchObject({
    orderId: "o1",
    lines: [
      { lineNo: 1, quantity: 25.5, batches: [{ batch: "B7", expiryDate: "2027-03-31", quantity: 25.5 }] },
    ],
  });
});

it("shows why an approved receipt is not in stock and posts it again", async () => {
  const user = userEvent.setup();
  permissions = ["proc.receipts.approve"];
  params = { id: "r1" };
  let now = { ...receipt, status: "Approved", postingError: "The period is closed." as string | null };
  answers({
    "GET /api/v1/proc/goods-receipts/r1": () => now,
    "POST /api/v1/proc/goods-receipts/r1/post": () => {
      now = { ...now, postedAt: "2026-12-05T08:00:00Z", postingError: null };
      return now;
    },
  });
  show(<ReceiptScreen />);
  expect(await screen.findByText("The period is closed.")).toBeVisible();
  expect(within(screen.getByRole("table")).getByText("B7, 31 Mar 2027: 60")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Post again" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Post again" }));
  await waitFor(() => expect(screen.queryByText("The period is closed.")).toBeNull());
});

it("shows the exchange rate of a foreign receipt and what the goods cost in stock", async () => {
  params = { id: "r1" };
  const lines = [{ ...receipt.lines[0], unitPrice: 10, unitCost: 1295.5 }];
  answers({
    "GET /api/v1/proc/goods-receipts/r1": {
      ...receipt,
      status: "Approved",
      postedAt: "2026-12-05T08:00:00Z",
      exchangeRate: 129.55,
      rateDate: "2026-12-01",
      lines,
    },
  });
  show(<ReceiptScreen />);
  expect(await screen.findByText("129.55 of 01 Dec 2026")).toBeVisible();
  expect(within(screen.getByRole("table")).getByText("1,295.50")).toBeVisible();
});

it("matches a supplier invoice at the order's price, with the total to compare", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [ordersPath]: [
      { ...order, id: "o0", number: "PO-000002", supplierName: "Not received yet" },
      { ...order, state: "Closed", lines: [{ ...line, received: 60, invoiced: 10 }] },
    ],
    "POST /api/v1/proc/supplier-invoices": { id: "v1", number: "PI-000001", billNumber: "BILL-000001" },
  });
  show(<NewSupplierInvoiceScreen />);
  await user.click(await screen.findByRole("combobox", { name: /Purchase order/ }));
  expect(screen.queryByRole("option", { name: /Not received yet/ })).toBeNull();
  await user.keyboard("mills{Enter}");
  expect(screen.getByRole("textbox", { name: /Printing paper/ })).toHaveValue("50");
  expect(await screen.findByText("29,000.00")).toBeVisible(); // 50 x 500 + 16%
  await user.type(screen.getByRole("textbox", { name: /Supplier's invoice number/ }), "PM-889");
  await user.click(screen.getByRole("button", { name: "Make the bill" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/supplier-invoices/v1"));
  expect(sent("POST /api/v1/proc/supplier-invoices")).toMatchObject({
    orderId: "o1",
    supplierInvoiceNumber: "PM-889",
    lines: [{ lineNo: 1, quantity: 50, unitPrice: 500 }],
  });
});

it("corrects an order that waits: the form has what it says, keeps the number, and closes its own tab", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  permissions = ["proc.orders.edit"];
  const waiting = { ...order, status: "Pending", verifiedBy: null };
  answers({
    ...lists,
    "GET /api/v1/proc/purchase-orders/o1": waiting,
    "PUT /api/v1/proc/purchase-orders/o1": waiting,
  });
  const page = show(<OrderScreen />);
  await user.click(await screen.findByRole("button", { name: "Correct" }));
  expect(open).toHaveBeenLastCalledWith("/proc/purchase-orders/o1/correct");
  page.unmount();

  show(<CorrectOrderScreen />);
  expect(await screen.findByRole("heading", { name: "Correct PO-000001" })).toBeVisible();
  const quantity = screen.getByRole("textbox", { name: /Quantity/ });
  expect(quantity).toHaveValue("100");
  await user.clear(quantity);
  await user.type(quantity, "80");
  await user.click(screen.getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/proc/purchase-orders/o1"));
  expect(close).toHaveBeenCalled();
  expect(sent("PUT /api/v1/proc/purchase-orders/o1")).toMatchObject({
    supplierCode: "S1",
    warehouseCode: "MAIN",
    lines: [{ itemCode: "PAPER", expenseAccountCode: null, quantity: 80, unitPrice: 500, taxCode: "V16" }],
  });
});

it("offers no correction once decided, or without the permission", async () => {
  params = { id: "o1" };
  permissions = ["proc.orders.edit"];
  answers({ ...lists, "GET /api/v1/proc/purchase-orders/o1": order });
  const decided = show(<OrderScreen />);
  await screen.findByRole("heading", { name: /PO-000001/ });
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
  decided.unmount();
  permissions = [];
  answers({ ...lists, "GET /api/v1/proc/purchase-orders/o1": { ...order, status: "Pending" } });
  show(<OrderScreen />);
  await screen.findByRole("heading", { name: /PO-000001/ });
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
});

it("does not decide on an order that was corrected meanwhile: it shows the new one first", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  permissions = ["proc.orders.approve"];
  let now: object = { ...order, status: "Pending", createdBy: "bob", changedBy: "bob" };
  answers({
    ...lists,
    "GET /api/v1/proc/purchase-orders/o1": () => now,
    "POST /api/v1/proc/purchase-orders/o1/approve": () => {
      now = { ...now, changedBy: "carol", changedAt: "2026-12-02T08:00:00Z", notes: "Only 80 now" };
      return new Response(
        JSON.stringify({ status: 409, code: "audit.changed_since_seen", detail: "Corrected." }),
        { status: 409, headers: { "content-type": "application/problem+json" } },
      );
    },
  });
  show(<OrderScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Approve" }));
  expect(await screen.findByText("Only 80 now")).toBeVisible();
  expect(screen.queryByRole("dialog")).toBeNull();
  expect(screen.getByText("Corrected by").parentElement).toHaveTextContent("carol");
  expect(sent("POST /api/v1/proc/purchase-orders/o1/approve")).toMatchObject({
    changedAt: "2026-12-01T08:00:00Z",
  });
});

const sentBack = {
  id: "b1",
  number: "PRT-000001",
  orderId: "o1",
  orderNumber: "PO-000001",
  supplierCode: "S1",
  receiptId: "r1",
  receiptNumber: "GRN-000001",
  invoiceId: "i1",
  invoiceNumber: "PI-000001",
  date: "2026-12-06",
  reason: "Damp",
  debitNoteId: "n1",
  debitNoteNumber: "DBN-000001",
  stockDocumentNumber: "SI-000001",
  postedAt: "2026-12-06T08:00:00Z" as string | null,
  postingError: null as string | null,
  status: "Approved",
  verifiedBy: "bob",
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "ann",
  createdAt: "2026-12-06T08:00:00Z",
  lines: [
    { orderLineNo: 1, itemCode: "PAPER", description: "Printing paper A4", quantity: 10, unitPrice: 500 },
  ],
};

it("sends goods back off a supplier invoice, all of them out of stock", async () => {
  const user = userEvent.setup();
  params = { id: "r1" };
  answers({
    ...lists,
    "GET /api/v1/proc/goods-receipts/r1": {
      ...receipt,
      status: "Approved",
      postedAt: "2026-12-04T09:00:00Z",
    },
    "GET /api/v1/proc/purchase-orders/o1": { ...order, lines: [{ ...line, received: 60, invoiced: 60 }] },
    "GET /api/v1/proc/supplier-invoices": [
      {
        id: "i1",
        supplierInvoiceNumber: "PM-77",
        billNumber: "BILL-000004",
        lines: [{ orderLineNo: 1, quantity: 60, unitPrice: 500 }],
      },
    ],
    "GET /api/v1/proc/returns": [sentBack],
    "POST /api/v1/proc/returns": { ...sentBack, id: "b2", status: "Pending", postedAt: null },
  });
  show(<NewReturnScreen />);
  const invoice = await screen.findByRole("combobox", { name: /Take off supplier invoice/ });
  expect(
    within(invoice)
      .getAllByRole("option")
      .map((o) => o.textContent),
  ).toEqual(["PM-77 (BILL-000004)"]);
  expect(screen.getByRole("listitem")).toHaveTextContent("Can be returned50");
  await user.type(screen.getByRole("textbox", { name: /Returned now/ }), "5");
  await user.type(screen.getByRole("textbox", { name: /Reason/ }), "Torn");
  expect(screen.queryByRole("checkbox")).toBeNull();
  await user.click(screen.getByRole("button", { name: "Save return" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/returns/b2"));
  expect(sent("POST /api/v1/proc/returns")).toMatchObject({
    receiptId: "r1",
    invoiceId: "i1",
    reason: "Torn",
    lines: [{ lineNo: 1, quantity: 5 }],
  });
});

it("shows a return to a supplier with its debit note", async () => {
  params = { id: "b1" };
  permissions = ["fin.ap.view"];
  answers({ ...lists, "GET /api/v1/proc/returns/b1": sentBack });
  show(<ReturnScreen />);
  expect(await screen.findByRole("link", { name: "DBN-000001" })).toHaveAttribute(
    "href",
    "/ledger/payables/debit-notes/n1",
  );
  expect(screen.getByText("Sent back")).toBeVisible();
});

const landed = {
  id: "lc1",
  number: "LC-000001",
  date: "2026-12-10",
  reference: "BL-778",
  notes: null,
  warehouseCode: "MAIN",
  total: 3000,
  inStock: 2000,
  stockDocumentNumber: "SV-000001",
  postedAt: "2026-12-11T08:00:00Z",
  postingError: null,
  status: "Approved",
  verifiedBy: "bob",
  verifiedAt: "2026-12-11T08:00:00Z",
  verifierRemarks: null,
  createdBy: "ann",
  createdAt: "2026-12-10T08:00:00Z",
  receipts: [{ receiptId: "r1", receiptNumber: "GRN-000001", orderNumber: "PO-000001" }],
  costs: [{ description: "Sea freight", amount: 3000, basis: "Weight", itemCode: null }],
  items: [
    {
      itemCode: "PAPER",
      description: "Printing paper A4",
      quantity: 60,
      value: 30000,
      weight: 150,
      share: 3000,
      unitCost: 500,
      landedUnitCost: 550,
    },
  ],
};

it("shares freight over goods received, and shows it before it is saved", async () => {
  const user = userEvent.setup();
  params = { id: "r1" };
  const received = { ...receipt, status: "Approved", postedAt: "2026-12-04T09:00:00Z" };
  answers({
    "GET /api/v1/proc/goods-receipts": [
      received,
      { ...received, id: "r2", number: "GRN-000002" },
      { ...received, id: "r3", number: "GRN-000003", warehouseCode: "SHOP" },
      { ...receipt, id: "r4", number: "GRN-000004" },
    ],
    "POST /api/v1/proc/landed-costs/preview": landed.items,
    "POST /api/v1/proc/landed-costs": { ...landed, status: "Pending", postedAt: null },
  });
  show(<NewLandedCostScreen />);
  expect(await screen.findByRole("button", { name: "Remove GRN-000001" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Save landed cost" })).toBeDisabled();
  // Only what is in stock, in the same warehouse.
  await user.click(screen.getByRole("combobox", { name: "Add a goods receipt" }));
  expect(screen.getAllByRole("option").map((o) => o.textContent)).toEqual([
    "GRN-000002, Printing paper A4PO-000001",
  ]);
  await user.click(screen.getByRole("option"));
  await user.type(screen.getByRole("textbox", { name: /^Cost/ }), "Sea freight");
  await user.type(screen.getByRole("textbox", { name: /Amount/ }), "3000");
  await user.selectOptions(screen.getByRole("combobox", { name: /Shared by/ }), "Weight");
  await user.click(screen.getByRole("button", { name: "Show the shares" }));
  expect(await screen.findByRole("table", { name: "What each item costs" })).toHaveTextContent("550.00");
  // What was typed since makes the shares old.
  await user.type(screen.getByRole("textbox", { name: /Amount/ }), "0");
  expect(screen.queryByRole("table", { name: "What each item costs" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Save landed cost" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/landed-costs/lc1"));
  expect(sent("POST /api/v1/proc/landed-costs")).toMatchObject({
    receiptIds: ["r1", "r2"],
    costs: [{ description: "Sea freight", amount: 30000, basis: "Weight", itemCode: null }],
  });
});

it("shows how much of a landed cost was for goods already gone", async () => {
  params = { id: "lc1" };
  answers({ "GET /api/v1/proc/landed-costs/lc1": landed });
  show(<LandedCostScreen />);
  expect(await screen.findByRole("link", { name: "GRN-000001" })).toHaveAttribute(
    "href",
    "/proc/goods-receipts/r1",
  );
  expect(screen.getByText("For goods already gone").parentElement).toHaveTextContent("1,000.00");
});

const shipment = {
  id: "s1",
  number: "SHP-000001",
  state: "Arrived",
  late: false,
  mode: "Sea",
  carrier: "Maersk Tema",
  transportNumber: "BL-778",
  containers: null,
  port: "Mombasa",
  agent: null,
  declarationNumber: null,
  entryNumber: null,
  notes: null,
  departedOn: "2026-11-02",
  expectedOn: "2026-11-28",
  arrivedOn: "2026-11-30",
  freeUntil: "2026-12-06",
  clearedOn: null,
  closedAt: null,
  closedBy: null,
  createdBy: "ann",
  createdAt: "2026-11-01T08:00:00Z",
  changedBy: "bob",
  changedAt: "2026-11-30T08:00:00Z",
  revision: 3,
  expectedCosts: 5000,
  actualCosts: 0,
  papersMissing: 1,
  orders: [{ orderId: "o1", orderNumber: "PO-000001", supplierName: "Paper Mills" }],
  papers: [{ kind: "Bill of lading", number: "BL-778", receivedOn: null }],
  costs: [{ description: "Sea freight", amount: 5000, basis: "Weight" }],
  receipts: [
    {
      receiptId: "r1",
      receiptNumber: "GRN-000001",
      orderNumber: "PO-000001",
      date: "2026-12-04",
      status: "Approved",
      posted: true,
    },
  ],
  landedCosts: [],
  items: [],
};

it("starts the file of an import from its order", async () => {
  const user = userEvent.setup();
  params = { order: "o1" };
  answers({
    "GET /api/v1/proc/purchase-orders": [
      { ...order, status: "Approved" },
      { ...order, id: "o2", number: "PO-000002", status: "Approved" },
      { ...order, id: "o3", number: "PO-000003", status: "Pending" },
    ],
    "POST /api/v1/proc/shipments": shipment,
  });
  show(<NewShipmentScreen />);
  expect(await screen.findByText("PO-000001, Paper Mills")).toBeVisible();
  // Two orders in one container; one that waits for approval is not on its way.
  await user.click(screen.getByRole("combobox", { name: "Add a purchase order" }));
  expect(screen.getAllByRole("option").map((o) => o.textContent)).toContain("PO-000002, Paper Mills");
  expect(screen.queryByRole("option", { name: /PO-000003/ })).toBeNull();
  await user.click(screen.getByRole("option", { name: /PO-000002/ }));
  await user.type(screen.getByRole("textbox", { name: "Arrives at" }), "Mombasa");
  await user.click(screen.getByRole("button", { name: "Save shipment" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/proc/shipments/s1"));
  expect(sent("POST /api/v1/proc/shipments")).toMatchObject({
    orderIds: ["o1", "o2"],
    mode: "Sea",
    port: "Mombasa",
    agent: null,
    papers: [
      { kind: "Commercial invoice", receivedOn: null },
      { kind: "Packing list" },
      { kind: "Bill of lading" },
      { kind: "Certificate of origin" },
    ],
    costs: [],
    revision: null,
  });
});

it("changes a shipment as it was seen, and keeps an order whose goods came in", async () => {
  const user = userEvent.setup();
  params = { id: "s1" };
  answers({
    "GET /api/v1/proc/shipments/s1": shipment,
    "GET /api/v1/proc/purchase-orders": [],
    "PUT /api/v1/proc/shipments/s1": shipment,
  });
  show(<ChangeShipmentScreen />);
  expect(await screen.findByRole("button", { name: "Remove PO-000001" })).toBeDisabled();
  await user.type(screen.getByLabelText("Cleared on"), "2026-12-05");
  await user.click(screen.getByRole("button", { name: "Save shipment" }));
  await waitFor(() =>
    expect(sent("PUT /api/v1/proc/shipments/s1")).toMatchObject({
      clearedOn: "2026-12-05",
      revision: 3,
      costs: [{ description: "Sea freight", amount: 5000, basis: "Weight" }],
    }),
  );
});

it("warns about storage and closes a shipment", async () => {
  const user = userEvent.setup();
  params = { id: "s1" };
  permissions = ["proc.orders.edit", "proc.receipts.edit"];
  answers({
    "GET /api/v1/proc/shipments/s1": { ...shipment, late: true },
    "POST /api/v1/proc/shipments/s1/close": { ...shipment, state: "Closed" },
  });
  show(<ShipmentScreen />);
  expect(await screen.findByText(/free days have ended/)).toBeVisible();
  expect(screen.getByRole("table", { name: "Papers" })).toHaveTextContent("Still to come");
  await user.click(screen.getByRole("button", { name: "Add freight or duty" }));
  expect(open).toHaveBeenCalledWith("/proc/shipments/s1/costs");
  await user.click(screen.getByRole("button", { name: "Close shipment" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Close shipment" }));
  await waitFor(() => expect(sent("POST /api/v1/proc/shipments/s1/close")).toEqual({}));
});

it("starts the real costs with those that were expected", async () => {
  params = { shipment: "s1" };
  const came = { ...receipt, status: "Approved", postedAt: "2026-12-04T09:00:00Z", shipmentId: "s1" };
  answers({
    "GET /api/v1/proc/goods-receipts": [came, { ...came, id: "r2", number: "GRN-000002", shipmentId: null }],
    "GET /api/v1/proc/shipments/s1": shipment,
  });
  show(<NewLandedCostScreen />);
  expect(await screen.findByRole("button", { name: "Remove GRN-000001" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Remove GRN-000002" })).toBeNull();
  expect(screen.getByRole("textbox", { name: /^Cost/ })).toHaveValue("Sea freight");
  expect(screen.getByRole("button", { name: "Save landed cost" })).toBeEnabled();
});

it("receives goods with the shipment their order is on", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  answers({
    "GET /api/v1/proc/purchase-orders": [{ ...order, status: "Approved" }],
    "GET /api/v1/proc/choices": { suppliers: [], items: [], accounts: [], warehouses: [], taxCodes: [] },
    "GET /api/v1/proc/shipments": [
      shipment,
      { ...shipment, id: "s2", number: "SHP-000002", state: "Closed" },
    ],
    "POST /api/v1/proc/goods-receipts": receipt,
  });
  show(<NewReceiptScreen />);
  const came = await screen.findByRole("combobox", { name: "Came with shipment" });
  expect(came).toHaveValue("s1");
  expect(within(came).queryByRole("option", { name: /SHP-000002/ })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  await waitFor(() => expect(sent("POST /api/v1/proc/goods-receipts")).toMatchObject({ shipmentId: "s1" }));
});
