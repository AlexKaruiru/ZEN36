// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { SalesOrder } from "@/lib/api/sales/selling";
import { fakeBackend, pick, show } from "@/test/harness";
import DeliveryScreen from "./delivery";
import NewDeliveryScreen from "./delivery-new";
import NewSalesInvoiceScreen from "./invoice-new";
import OrderScreen from "./order";
import NewOrderScreen, { CorrectOrderScreen } from "./order-new";
import { canDeliver, canInvoice, orderProgress } from "./shared";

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
const { answers, calls, sent } = fakeBackend();

const line = {
  lineNo: 1,
  itemCode: "SODA" as string | null,
  incomeAccountCode: "4000",
  description: "Soda 500ml",
  quantity: 100,
  unitPrice: 80,
  taxCode: "V16",
  net: 8000,
  delivered: 0,
  invoiced: 0,
};
const order: SalesOrder = {
  id: "o1",
  number: "SO-000001",
  customerCode: "C1",
  customerName: "Hill Hotel",
  currencyCode: "KES",
  orderDate: "2026-12-01",
  expectedDate: null,
  warehouseCode: "SHOP",
  reference: null,
  notes: null,
  state: "Open",
  netTotal: 8000,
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
const delivery = {
  id: "d1",
  number: "DN-000001",
  orderId: "o1",
  orderNumber: "SO-000001",
  date: "2026-12-04",
  warehouseCode: "SHOP",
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
  lines: [{ orderLineNo: 1, itemCode: "SODA", description: "Soda 500ml", quantity: 60, unitPrice: 80 }],
};
const ordersPath = "GET /api/v1/sales/sales-orders";
const lists = {
  "GET /api/v1/ledger/ar/customers": [
    { id: "c1", code: "C1", name: "Hill Hotel", currencyCode: "KES", isActive: true, paymentTermsDays: 30 },
  ],
  "GET /api/v1/inv/items": [{ id: "i1", code: "SODA", name: "Soda 500ml", isActive: true }],
  "GET /api/v1/inv/warehouses": [{ id: "w1", code: "SHOP", name: "Shop floor", isActive: true }],
  "GET /api/v1/inv/accounts": [
    { code: "4000", name: "Sales", type: "Income" },
    { code: "4100", name: "Transport", type: "Income" },
    { code: "6100", name: "Repairs", type: "Expense" },
  ],
  "GET /api/v1/inv/balances": [{ itemCode: "SODA", warehouseCode: "SHOP", quantity: 40 }],
  "GET /api/v1/ledger/tax-codes": [
    { code: "V16", rate: 16, outputAccountCode: "2200", isActive: true, status: "Approved" },
  ],
  "GET /api/v1/sales/deliveries": [],
  "GET /api/v1/sales/sales-invoices": [],
};

beforeEach(() => {
  permissions = [];
  params = {};
  open.mockReset();
});

it("tells how far an order is, and what can still be done with it", () => {
  const at = (l: Partial<typeof line>, o: Partial<SalesOrder> = {}) => ({
    ...order,
    ...o,
    lines: [{ ...line, ...l }],
  });
  const progress = (o: SalesOrder) => orderProgress(o, "2026-12-10");
  expect(progress(order)).toBe("ordered");
  expect(progress(at({ delivered: 60 }))).toBe("partDelivered");
  expect(progress(at({ delivered: 60 }, { expectedDate: "2026-12-09" }))).toBe("late");
  expect(progress(at({ delivered: 100 }, { expectedDate: "2026-12-09" }))).toBe("delivered");
  const early = at({ delivered: 60 }, { state: "Closed" });
  expect([canDeliver(early), canInvoice(early)]).toEqual([false, true]);
  expect(canDeliver({ ...order, status: "Pending" })).toBe(false);
});

it("sells a stock item and a service, each to an income account", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/sales/sales-orders": { ...order, status: "Pending" } });
  show(<NewOrderScreen />);
  await pick(user, await screen.findByRole("combobox", { name: /Customer/ }), "hill");
  expect(screen.queryByRole("combobox", { name: /Deliver from/ })).toBeNull();
  await user.click(screen.getByRole("combobox", { name: /Stock item or account/ }));
  await waitFor(() => expect(screen.getByRole("option", { name: /Soda/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Repairs/ })).toBeNull();
  await user.keyboard("soda{Enter}");
  await pick(user, screen.getByRole("combobox", { name: /Deliver from/ }), "shop");
  await pick(user, screen.getByRole("combobox", { name: /Income account for stock items/ }), "4000");
  await user.type(screen.getByRole("textbox", { name: /Unit price/ }), "80");
  await user.click(screen.getByRole("button", { name: "Add line" }));
  const second = screen.getAllByRole("combobox", { name: /Stock item or account/ })[1] as HTMLElement;
  await pick(user, second, "transport");
  await user.type(screen.getAllByRole("textbox", { name: /^Description/ })[1] as HTMLElement, "To Naivasha");
  await user.type(screen.getAllByRole("textbox", { name: /Unit price/ })[1] as HTMLElement, "1,200");
  await user.click(screen.getByRole("button", { name: "Save order" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/sales/sales-orders/o1"));
  const request = sent("POST /api/v1/sales/sales-orders");
  expect(request).toMatchObject({
    customerCode: "C1",
    warehouseCode: "SHOP",
    lines: [
      { itemCode: "SODA", incomeAccountCode: "4000", description: "Soda 500ml", unitPrice: 80 },
      { itemCode: null, incomeAccountCode: "4100", description: "To Naivasha", unitPrice: 1200 },
    ],
  });
  expect(request).not.toHaveProperty("itemAccountCode");
});

it("cancels an order nothing went out on, closes one with deliveries", async () => {
  const user = userEvent.setup();
  permissions = ["sales.orders.edit", "sales.deliveries.edit", "sales.invoices.create"];
  params = { id: "o1" };
  let now: SalesOrder = order;
  answers({
    ...lists,
    "GET /api/v1/sales/sales-orders/o1": () => now,
    "POST /api/v1/sales/sales-orders/o1/cancel": () => {
      now = { ...order, state: "Cancelled" };
      return now;
    },
  });
  const first = show(<OrderScreen />);
  expect(await screen.findByRole("button", { name: "Deliver goods" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Invoice deliveries" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Cancel order" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Cancel order" }));
  expect(await screen.findByText("Cancelled")).toBeVisible();
  first.unmount();

  now = { ...order, lines: [{ ...line, delivered: 60 }] };
  show(<OrderScreen />);
  expect(await screen.findByRole("button", { name: "Close order" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Invoice deliveries" })).toBeVisible();
});

it("delivers what is left, saying what is in stock only to those who may see it", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  answers({
    ...lists,
    [ordersPath]: [{ ...order, lines: [{ ...line, delivered: 30 }] }],
    "POST /api/v1/sales/deliveries": delivery,
  });
  const first = show(<NewDeliveryScreen />);
  const quantity = await screen.findByRole("textbox", { name: /Soda/ });
  expect(quantity).toHaveValue("70");
  expect(calls().some((c) => c.includes("/inv/balances"))).toBe(false);
  first.unmount();

  permissions = ["inv.stock.view"];
  show(<NewDeliveryScreen />);
  expect(await screen.findByText("40 in stock")).toBeVisible();
  const again = screen.getByRole("textbox", { name: /Soda/ });
  await user.clear(again);
  await user.type(again, "40");
  await user.click(screen.getByRole("button", { name: "Save delivery" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/sales/deliveries/d1"));
  expect(sent("POST /api/v1/sales/deliveries")).toMatchObject({
    orderId: "o1",
    lines: [{ lineNo: 1, quantity: 40 }],
  });
});

it("shows why an approved delivery is still in stock and posts it again", async () => {
  const user = userEvent.setup();
  permissions = ["sales.deliveries.approve"];
  params = { id: "d1" };
  let now = { ...delivery, status: "Approved", postingError: "Not enough stock." as string | null };
  answers({
    "GET /api/v1/sales/deliveries/d1": () => now,
    "POST /api/v1/sales/deliveries/d1/post": () => {
      now = { ...now, postedAt: "2026-12-05T08:00:00Z", postingError: null };
      return now;
    },
  });
  show(<DeliveryScreen />);
  expect(await screen.findByText("Not enough stock.")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Post again" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Post again" }));
  await waitFor(() => expect(screen.queryByText("Not enough stock.")).toBeNull());
});

it("invoices what was delivered, with the total", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [ordersPath]: [
      { ...order, id: "o0", number: "SO-000002", customerName: "Not delivered yet" },
      { ...order, state: "Closed", lines: [{ ...line, delivered: 60, invoiced: 10 }] },
    ],
    "POST /api/v1/sales/sales-invoices": { id: "v1", number: "SIV-000001", arInvoiceNumber: "INV-000001" },
  });
  show(<NewSalesInvoiceScreen />);
  await user.click(await screen.findByRole("combobox", { name: /Sales order/ }));
  expect(screen.queryByRole("option", { name: /Not delivered yet/ })).toBeNull();
  await user.keyboard("hill{Enter}");
  expect(await screen.findByText("4,640.00")).toBeVisible(); // 50 x 80 + 16%
  await user.click(screen.getByRole("button", { name: "Make the invoice" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/sales/sales-invoices/v1"));
  expect(sent("POST /api/v1/sales/sales-invoices").lines).toEqual([{ lineNo: 1, quantity: 50 }]);
});

it("keeps the income account of each item when an order is corrected", async () => {
  const user = userEvent.setup();
  params = { id: "o1" };
  const waiting = {
    ...order,
    status: "Pending",
    lines: [
      { ...line, incomeAccountCode: "4000" },
      { ...line, lineNo: 2, itemCode: "WATER", description: "Water", incomeAccountCode: "4100" },
    ],
  };
  const path = "/api/v1/sales/sales-orders/o1";
  answers({ ...lists, [`GET ${path}`]: waiting, [`PUT ${path}`]: waiting });
  show(<CorrectOrderScreen />);
  await user.click(await screen.findByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(close).toHaveBeenCalled());
  expect(sent(`PUT ${path}`)).toMatchObject({
    lines: [
      { itemCode: "SODA", incomeAccountCode: "4000" },
      { itemCode: "WATER", incomeAccountCode: "4100" },
    ],
  });
});
