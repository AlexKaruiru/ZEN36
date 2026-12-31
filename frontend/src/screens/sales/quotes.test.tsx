// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { ListPrice, SalesQuote } from "@/lib/api/sales/quotes";
import { fakeBackend, pick, show } from "@/test/harness";
import { OrderFromQuoteScreen } from "./order-new";
import { quotePaper } from "./papers";
import PriceListScreen, { whenOf } from "./price-list";
import PriceListsScreen from "./price-lists";
import { readPrices } from "./prices-file";
import QuoteScreen from "./quote";
import NewQuoteScreen from "./quote-new";
import { quoteState } from "./shared";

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

const quote: SalesQuote = {
  id: "q1",
  number: "QUO-000001",
  customerCode: "C1",
  customerName: "Hill Hotel",
  currencyCode: "KES",
  quoteDate: "2026-12-01",
  validUntil: "2099-12-31",
  reference: null,
  notes: "Paid in 30 days",
  outcome: "Open",
  declineReason: null,
  orderId: null,
  orderNumber: null,
  netTotal: 855,
  taxTotal: 136.8,
  status: "Approved",
  verifiedBy: "bob",
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "ann",
  createdAt: "2026-12-01T08:00:00Z",
  changedBy: "ann",
  changedAt: "2026-12-01T08:00:00Z",
  lines: [
    {
      lineNo: 1,
      itemCode: "SODA",
      incomeAccountCode: "4000",
      description: "Soda 500ml",
      quantity: 10,
      basePrice: 95,
      discountPercent: 10,
      unitPrice: 85.5,
      agreedPrice: 90.25,
      offerCode: null,
      offerName: null,
      taxCode: "V16",
      net: 855,
      tax: 136.8,
    },
  ],
};
const lists = {
  "GET /api/v1/sales/choices": {
    baseCurrencyCode: "KES",
    customers: [{ code: "C1", name: "Hill Hotel", currencyCode: "KES", isActive: true }],
    items: [{ code: "SODA", name: "Soda 500ml", isActive: true, taxCode: "V16" }],
    warehouses: [{ code: "SHOP", name: "Shop floor", isActive: true }],
    incomeAccounts: [
      { code: "4000", name: "Sales", isActive: true },
      { code: "4100", name: "Transport", isActive: true },
    ],
    taxCodes: [{ code: "V16", name: "VAT", rate: 16 }],
  },
  "GET /api/v1/sales/prices": {
    priceListCode: "RETAIL",
    priceListName: "Retail",
    discountPercent: 5,
    prices: [
      { itemCode: "SODA", minQuantity: 0, unitPrice: 100 },
      { itemCode: "SODA", minQuantity: 10, unitPrice: 95 },
    ],
    offers: [],
  },
};

beforeEach(() => {
  permissions = [];
  params = {};
  open.mockReset();
  close.mockReset();
});

const box = (name: RegExp, at = 0) => screen.getAllByRole("textbox", { name })[at] as HTMLElement;

it("fills in the price for the quantity and the customer's discount, until the user types their own", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/sales/quotes": quote });
  show(<NewQuoteScreen />);
  await pick(user, await screen.findByRole("combobox", { name: /Customer/ }), "hill");
  expect(await screen.findByText(/Prices from Retail\. This customer gets 5% off\./)).toBeVisible();
  await pick(user, screen.getByRole("combobox", { name: /Stock item or account/ }), "soda");
  await waitFor(() => expect(box(/Unit price/)).toHaveValue("100"));
  expect(box(/Discount/)).toHaveValue("5");
  expect(screen.getByRole("combobox", { name: "Tax" })).toHaveValue("V16"); // what the item is sold with

  await user.clear(box(/Quantity/));
  await user.type(box(/Quantity/), "10");
  expect(box(/Unit price/)).toHaveValue("95");
  await user.clear(box(/Discount/));
  await user.type(box(/Discount/), "10");
  expect(screen.getByText("Usually 90.25")).toBeVisible();
  await user.type(box(/Quantity/), "0"); // 100: what was typed stays
  expect(box(/Discount/)).toHaveValue("10");

  await pick(user, screen.getByRole("combobox", { name: /Income account/ }), "4000");
  await user.click(screen.getByRole("button", { name: "Save quote" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/sales/quotes/q1"));
  expect(sent("POST /api/v1/sales/quotes")).toMatchObject({
    customerCode: "C1",
    customerName: null,
    lines: [
      { itemCode: "SODA", incomeAccountCode: "4000", quantity: 100, unitPrice: 95, discountPercent: 10 },
    ],
  });
});

it("quotes somebody who is not a customer yet", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/sales/quotes": quote });
  show(<NewQuoteScreen />);
  await user.click(await screen.findByRole("checkbox", { name: "Not a customer yet" }));
  await user.type(box(/Quote for/), "New Cafe");
  await pick(user, screen.getByRole("combobox", { name: /Stock item or account/ }), "transport");
  await user.type(box(/^Description/), "To Naivasha");
  await user.type(box(/Unit price/), "1200");
  await user.click(screen.getByRole("button", { name: "Save quote" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent("POST /api/v1/sales/quotes")).toMatchObject({
    customerCode: null,
    customerName: "New Cafe",
    currencyCode: "KES",
    lines: [{ itemCode: null, incomeAccountCode: "4100", unitPrice: 1200 }],
  });
});

const soda = {
  code: "OFF-000001",
  name: "Soda week",
  kind: "PercentOff",
  value: 10,
  quantity: null,
  freeQuantity: null,
  items: ["SODA"],
};
const offered = {
  ...lists,
  "GET /api/v1/sales/prices": { ...lists["GET /api/v1/sales/prices"], offers: [soda] },
};

it("takes off the offers of the day at the usual price only, and leaves it to the user", async () => {
  const user = userEvent.setup();
  answers({ ...offered, "POST /api/v1/sales/quotes": quote });
  show(<NewQuoteScreen />);
  await pick(user, await screen.findByRole("combobox", { name: /Customer/ }), "hill");
  await pick(user, screen.getByRole("combobox", { name: /Stock item or account/ }), "soda");
  expect(await screen.findByText("Soda week: 85.50 each")).toBeVisible(); // 100 less 5%, less 10%
  const offers = screen.getByRole("checkbox", { name: "Take off the offers of the day" });
  expect(offers).toBeChecked();
  await user.click(offers);
  expect(screen.queryByText(/Soda week/)).toBeNull();
  await user.click(offers);
  await user.type(box(/Discount/), "0"); // 50%
  expect(screen.queryByText(/Soda week/)).toBeNull();
  expect(screen.getByText("Usually 95.00")).toBeVisible();

  await pick(user, screen.getByRole("combobox", { name: /Income account/ }), "4000");
  await user.click(screen.getByRole("button", { name: "Save quote" }));
  await waitFor(() => expect(sent("POST /api/v1/sales/quotes")).toMatchObject({ withOffers: true }));
});

it("keeps the offer of the quote on its order, also when it has ended", async () => {
  const user = userEvent.setup();
  params = { id: "q1" };
  const [line] = quote.lines;
  answers({
    ...lists,
    "GET /api/v1/sales/quotes/q1": {
      ...quote,
      lines: [{ ...line, unitPrice: 76.95, offerName: "Soda week" }],
    },
  });
  show(<OrderFromQuoteScreen />);
  expect(await screen.findByText("Soda week: 76.95 each")).toBeVisible();
  await user.type(box(/Quantity/), "0"); // not what was quoted
  expect(screen.queryByText(/Soda week/)).toBeNull();
});

it("makes an order with what was quoted, not with today's prices", async () => {
  const user = userEvent.setup();
  params = { id: "q1" };
  answers({
    ...lists,
    "GET /api/v1/sales/quotes/q1": quote,
    "POST /api/v1/sales/sales-orders": { id: "o1", number: "SO-000009", status: "Pending" },
  });
  show(<OrderFromQuoteScreen />);
  expect(await screen.findByText("From quote QUO-000001")).toBeVisible();
  await waitFor(() => expect(screen.getByText(/Prices from Retail/)).toBeVisible());
  await pick(user, screen.getByRole("combobox", { name: /Deliver from/ }), "shop");
  await user.click(screen.getByRole("button", { name: "Save order" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/sales/sales-orders/o1"));
  expect(close).toHaveBeenCalled();
  expect(sent("POST /api/v1/sales/sales-orders")).toMatchObject({
    quoteId: "q1",
    customerCode: "C1",
    lines: [{ incomeAccountCode: "4000", unitPrice: 95, discountPercent: 10 }],
  });
});

it("shows a quote below the usual price, and offers what can be done with it", async () => {
  const user = userEvent.setup();
  params = { id: "q1" };
  permissions = ["sales.orders.edit"];
  const path = "/api/v1/sales/quotes/q1";
  answers({ ...lists, [`GET ${path}`]: quote, [`POST ${path}/decline`]: { ...quote, outcome: "Declined" } });
  show(<QuoteScreen />);
  expect((await screen.findAllByText("Usually 90.25")).length).toBeGreaterThan(0);
  expect(screen.getAllByText("95.00 less 10%").length).toBeGreaterThan(0);
  await user.click(screen.getByRole("button", { name: "Make order" }));
  expect(open).toHaveBeenCalledWith("/sales/quotes/q1/order");
  await user.click(screen.getByRole("button", { name: "Mark as declined" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByRole("textbox"), "Too dear");
  await user.click(within(dialog).getByRole("button", { name: "Mark as declined" }));
  await waitFor(() => expect(sent(`POST ${path}/decline`)).toEqual({ reason: "Too dear" }));
});

it("only extends an expired quote", async () => {
  params = { id: "q1" };
  permissions = ["sales.orders.edit"];
  answers({ ...lists, "GET /api/v1/sales/quotes/q1": { ...quote, validUntil: "2026-01-01" } });
  show(<QuoteScreen />);
  expect(await screen.findByRole("button", { name: "Extend" })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Make order" })).toBeNull();
});

it("tells where a quote stands, and prints the discount only when there is one", () => {
  const on = (validUntil: string) => quoteState({ ...quote, validUntil }, "2026-12-10");
  expect([on("2026-12-09"), on("2026-12-10"), on("2026-12-13"), on("2026-12-14")]).toEqual([
    "expired",
    "ending",
    "ending",
    "open",
  ]);
  expect(quotePaper(quote).tables?.[0]?.columns).toHaveLength(7);
  const plain = { ...quote, lines: quote.lines.map((l) => ({ ...l, discountPercent: 0 })) };
  expect(quotePaper(plain).tables?.[0]?.columns).toHaveLength(6);
});

const price = (effectiveFrom: string, minQuantity = 0, id = effectiveFrom): ListPrice => ({
  id,
  itemCode: "SODA",
  minQuantity,
  effectiveFrom,
  unitPrice: 100,
  lastChangedBy: "ann",
});

it("knows which price is in force", () => {
  const all = [price("2026-01-01"), price("2026-06-01"), price("2027-01-01"), price("2026-01-01", 10)];
  expect(all.map((p) => whenOf(p, all, "2026-12-10"))).toEqual(["past", "now", "coming", "now"]);
});

it("reads pasted prices, and says which rows it cannot", () => {
  const known = new Set(["SODA", "WATER"]);
  const read = readPrices(
    "Item code\tPrice (KES)\tFrom quantity\nsoda\t1,200.50\t\nWATER\t40\t12\nWATER\t\t",
    "2027-01-01",
    known,
  );
  expect(read.prices).toEqual([
    { itemCode: "SODA", unitPrice: 1200.5, minQuantity: 0, effectiveFrom: "2027-01-01" },
    { itemCode: "WATER", unitPrice: 40, minQuantity: 12, effectiveFrom: "2027-01-01" },
  ]);
  const bad = readPrices("code,price,qty\nBEER,5,1\nSODA,x,1\nSODA,5,-1", "2027-01-01", known);
  expect(bad.problems).toEqual([
    { row: 2, reason: "item" },
    { row: 3, reason: "price" },
    { row: 4, reason: "quantity" },
  ]);
  expect(readPrices("SODA,5", "2027-01-01", known).noHeader).toBe(true);
});

const list = {
  code: "RETAIL",
  name: "Retail",
  currencyCode: "KES",
  isDefault: true,
  isActive: true,
  customers: 0,
};

it("adds a price from a day on", async () => {
  const user = userEvent.setup();
  params = { code: "RETAIL" };
  permissions = ["sales.prices.edit"];
  const path = "/api/v1/sales/price-lists/RETAIL";
  const now = { list, prices: [price("2026-01-01")] };
  answers({ ...lists, [`GET ${path}`]: now, [`POST ${path}/prices`]: now });
  show(<PriceListScreen />);
  await user.click(await screen.findByRole("button", { name: "Add price" }));
  const dialog = await screen.findByRole("dialog");
  await pick(user, within(dialog).getByRole("combobox", { name: /Item/ }), "soda");
  await user.type(within(dialog).getByRole("textbox", { name: /Unit price/ }), "105.5");
  await user.click(within(dialog).getByRole("button", { name: "Save price" }));
  await waitFor(() =>
    expect(sent(`POST ${path}/prices`).prices).toMatchObject([
      { itemCode: "SODA", unitPrice: 105.5, minQuantity: 0 },
    ]),
  );
});

it("gives a customer a discount of their own", async () => {
  const user = userEvent.setup();
  permissions = ["sales.prices.edit"];
  answers({
    ...lists,
    "GET /api/v1/sales/price-lists": [list],
    "GET /api/v1/sales/customer-terms": [],
    "PUT /api/v1/sales/customer-terms/C1": { customerCode: "C1", priceListCode: null, discountPercent: 5 },
  });
  show(<PriceListsScreen />);
  await user.click(await screen.findByRole("tab", { name: "Customer terms" }));
  await user.click(await screen.findByRole("button", { name: "Terms for a customer" }));
  const dialog = await screen.findByRole("dialog");
  await pick(user, within(dialog).getByRole("combobox", { name: /Customer/ }), "hill");
  await user.type(within(dialog).getByRole("textbox", { name: /Discount/ }), "5");
  await user.click(within(dialog).getByRole("button", { name: "Save terms" }));
  await waitFor(() =>
    expect(sent("PUT /api/v1/sales/customer-terms/C1")).toEqual({ priceListCode: null, discountPercent: 5 }),
  );
});
