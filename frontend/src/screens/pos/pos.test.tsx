// @vitest-environment jsdom
import { cleanup, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Sale, Shift } from "@/lib/api/pos/pos";
import { fakeBackend, pick, show } from "@/test/harness";
import {
  addItem,
  type BasketLine,
  basketTotal,
  findItems,
  isScan,
  likelyNotes,
  lineTotal,
  recall,
  settle,
  toHeld,
} from "./basket";
import CashReasonsScreen from "./cash-reasons";
import PaymentMethodsScreen from "./payment-methods";
import ShiftScreen from "./shift";
import ShiftsScreen from "./shifts";
import TillScreen from "./till";
import TillsScreen from "./tills";

const open = vi.fn();
const setUnsaved = vi.fn();
const setTitle = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "s1" }, setTitle, setUnsaved }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const shift: Shift = {
  id: "s1",
  number: "SHIFT-000001",
  tillCode: "T1",
  cashier: "Ann",
  status: "Open",
  openedAt: "2026-12-24T06:00:00Z",
  closedAt: null,
  openingFloat: 1000,
  cashIn: 0,
  cashOut: 0,
  salesCount: 1,
  voidedCount: 0,
  grossSales: 176,
  taxTotal: 16,
  cashTaken: 176,
  payments: [{ methodCode: "CASH", kind: "Cash", amount: 200 }],
  expectedCash: null,
  countedCash: null,
  variance: null,
  closeNote: null,
  posted: false,
  journalNumber: null,
  stockIssueNumber: null,
  postingError: null,
};
const sale: Sale = {
  id: "r1",
  number: "RCPT-000001",
  shiftId: "s1",
  clientReference: "x",
  soldAt: "2026-12-24T07:00:00Z",
  customerName: null,
  total: 176,
  change: 24,
  status: "Completed",
  voidReason: null,
  createdBy: "ann",
  lines: [
    {
      lineNo: 1,
      itemCode: "SODA",
      description: "Soda 500ml",
      quantity: 2,
      unitPrice: 58,
      gross: 116,
      net: 100,
      tax: 16,
      taxCode: "V16",
      pack: null,
      packSize: 1,
      listPrice: null,
      discount: 0,
    },
  ],
  payments: [{ methodCode: "CASH", kind: "Cash", amount: 200, reference: null }],
};
const till = {
  id: "t1",
  code: "T1",
  name: "Till 1",
  warehouseCode: "SHOP",
  cashAccountCode: "1020",
  isActive: true,
  openShiftId: null as string | null,
};
const unpriced = { groupCode: null, group: null, price: null, taxCode: null, barcodes: [], packs: [] };
const soda = {
  ...unpriced,
  code: "SODA",
  name: "Soda 500ml",
  unit: "btl",
  quantity: 3,
  lastPrice: 58,
  lastTaxCode: "V16",
};
const bread = {
  ...unpriced,
  code: "BREAD",
  name: "Bread",
  unit: "loaf",
  quantity: 0,
  lastPrice: null,
  lastTaxCode: null,
};
const methods = [
  { code: "CASH", name: "Cash", kind: "Cash", accountCode: null, isActive: true },
  { code: "MPESA", name: "M-Pesa", kind: "Mobile", accountCode: "1030", isActive: true },
  { code: "CARD", name: "Old card machine", kind: "Card", accountCode: "1010", isActive: false },
];
const setup = {
  "GET /api/v1/pos/tills": [till],
  "GET /api/v1/pos/payment-methods": methods,
  "GET /api/v1/pos/shifts/s1/held": [],
  "GET /api/v1/pos/tills/T1/catalog": {
    items: [bread, soda],
    taxCodes: [{ code: "V16", name: "VAT 16%", rate: 16 }],
    offers: [],
    utcOffset: 180,
  },
  "GET /api/v1/inv/warehouses": [{ id: "w1", code: "SHOP", name: "Shop floor", isActive: true }],
  "GET /api/v1/inv/accounts": [
    { code: "1030", name: "M-Pesa float", type: "Asset" },
    { code: "4500", name: "Shop sales", type: "Income" },
  ],
};
const shiftsPath = "GET /api/v1/pos/shifts";
const sellPath = "POST /api/v1/pos/sales";

beforeEach(() => {
  permissions = ["pos.view", "pos.shifts.open", "pos.shifts.close", "pos.sales.create"];
  for (const f of [open, setUnsaved, setTitle]) f.mockClear();
});

it("works out a basket as the backend does", () => {
  const line = (quantity: string, price: string): BasketLine => ({
    item: soda,
    pack: null,
    quantity,
    price,
    taxCode: "",
  });
  expect(lineTotal(line("0.335", "3"))).toBe(1.01); // 1.005 rounds up, though the computer holds 1.00499...
  expect(lineTotal(line("2", "58"))).toBe(116);
  for (const [quantity, price] of [
    ["", "58"],
    ["0", "58"],
    ["1", ""],
    ["1", "1.005"],
    ["0.00001", "5"],
  ] as const) {
    expect(lineTotal(line(quantity, price))).toBeNaN();
  }
  expect(basketTotal([line("1", "0.10"), line("1", "0.20")])).toBe(0.3);
  expect(basketTotal([line("1", "5"), line("1", "")])).toBeNaN();
  const twice = addItem(addItem([], soda), soda);
  expect(twice).toEqual([{ item: soda, pack: null, quantity: "2", price: "58.00", taxCode: "V16" }]);
});

it("finds an item by code, by part of its name, or not at all", () => {
  const cola = { ...soda, code: "SODA-L", name: "Soda 2 litre" };
  const items = [bread, soda, cola];
  expect(findItems(items, "soda").exact).toEqual({ item: soda, pack: null }); // the code itself, though two match
  expect(findItems(items, "litre")).toEqual({ matches: [cola], exact: undefined }); // one match, but not its code
  expect(findItems(items, "so")).toEqual({ matches: [soda, cola], exact: undefined });
  expect(findItems(items, "")).toEqual({ matches: items });
  expect(findItems(items, "milk").matches).toEqual([]);
});

it("tells a scanner from a person", () => {
  expect(isScan("6161100000012", 150)).toBe(true);
  expect(isScan("soda", 600)).toBe(false);
  expect(isScan("so", 10)).toBe(false);
});

it("gives change from cash only", () => {
  expect(settle(176, [{ kind: "Cash", amount: 200 }])).toEqual({
    paid: 200,
    change: 24,
    missing: 0,
    changeWithoutCash: false,
  });
  expect(settle(176, [{ kind: "Mobile", amount: 200 }]).changeWithoutCash).toBe(true);
  expect(settle(176, [{ kind: "Mobile", amount: 100 }]).missing).toBe(76);
  expect(
    settle(0.3, [
      { kind: "Cash", amount: 0.1 },
      { kind: "Mobile", amount: 0.2 },
    ]).missing,
  ).toBe(0);
  expect(settle(10, [{ kind: "Cash", amount: Number.NaN }]).missing).toBe(10);
  expect(likelyNotes(176)).toEqual([200, 500, 1000]);
  expect(likelyNotes(1000)).toEqual([]);
  expect(likelyNotes(1230)).toEqual([1250, 1300, 1400]);
});

it("opens a shift in the cashier's own name before anything is sold", async () => {
  const user = userEvent.setup();
  let mine: Shift[] = [{ ...shift, id: "s9", cashier: "bob" }];
  const inUse = { ...till, id: "t2", code: "T2", name: "Till 2", openShiftId: "s9" };
  answers({
    ...setup,
    "GET /api/v1/pos/tills": [till, inUse],
    [shiftsPath]: () => mine,
    "POST /api/v1/pos/shifts": () => {
      mine = [shift];
      return shift;
    },
  });
  show(<TillScreen />);
  const tills = await screen.findByLabelText(/^Till/);
  expect(within(tills).getAllByRole("option")).toHaveLength(1);
  const start = screen.getByRole("button", { name: "Open shift" });
  expect(start).toBeDisabled();
  await user.type(screen.getByLabelText(/^Money in the drawer/), "1,000");
  await user.click(start);
  await screen.findByText("Till T1, shift SHIFT-000001");
  expect(sent("POST /api/v1/pos/shifts")).toEqual({ tillCode: "T1", cashier: "ann", openingFloat: 1000 });
});

it("sells: scan, price, payment, change; and sends a lost sale again under the same reference", async () => {
  const user = userEvent.setup({ delay: null }); // as fast as a scanner, also on a busy PC
  let refuse = true;
  answers({
    ...setup,
    [shiftsPath]: [shift],
    [sellPath]: () => (refuse ? { status: 503, title: "Down", detail: "The backend is down." } : sale),
  });
  show(<TillScreen />);
  const search = await screen.findByRole("searchbox");
  expect(search).toHaveFocus();
  await user.type(search, "soda{Enter}");
  expect(search).toHaveValue("");
  await user.type(search, "Bread 400g{Enter}"); // scanned, and no item has it: nothing is added, and the next scan starts afresh
  expect(screen.getByRole("alert")).toHaveTextContent("Bread 400g is not known");
  await user.type(search, "Brea{Enter}"); // a scan that is only part of one item's code
  expect(screen.getByRole("alert")).toHaveTextContent("Brea is not known");
  expect(search).toHaveValue("");
  expect(screen.queryByLabelText("Price of Bread, with tax")).toBeNull();
  await user.click(screen.getByRole("button", { name: "One more: Soda 500ml" }));
  await user.click(screen.getByRole("button", { name: /^Bread/ }));
  expect(setUnsaved).toHaveBeenLastCalledWith(true);

  const pay = screen.getByRole("button", { name: "Take payment" });
  expect(pay).toBeDisabled(); // bread was never sold: no price yet
  await user.type(screen.getByLabelText("Price of Bread, with tax"), "60");
  expect(screen.getByRole("region", { name: "Basket" })).toHaveTextContent("Total176.00");
  await user.click(pay);

  const dialog = await screen.findByRole("dialog");
  await user.click(within(dialog).getByRole("button", { name: "200.00" }));
  expect(dialog).toHaveTextContent("Change24.00");
  await user.click(within(dialog).getByRole("button", { name: "Finish sale" }));
  await within(dialog).findByText("The backend is down.");
  const first = sent(sellPath);
  expect(first).toEqual({
    shiftId: "s1",
    clientReference: expect.stringMatching(/^web-/),
    soldAt: null,
    customerName: null,
    lines: [
      { itemCode: "SODA", pack: null, description: "Soda 500ml", quantity: 2, unitPrice: 58, taxCode: "V16" },
      { itemCode: "BREAD", pack: null, description: "Bread", quantity: 1, unitPrice: 60, taxCode: null },
    ],
    payments: [{ methodCode: "CASH", amount: 200, reference: null }],
  });

  refuse = false;
  await user.click(within(dialog).getByRole("button", { name: "Finish sale" }));
  await screen.findByRole("dialog", { name: "Change: 24.00" });
  expect(sent(sellPath)).toEqual(first);
  await user.click(screen.getByRole("button", { name: "Next sale" }));
  expect(screen.getByText("The basket is empty")).toBeInTheDocument();
  expect(setUnsaved).toHaveBeenLastCalledWith(false);

  await user.click(screen.getByRole("button", { name: /^Soda/ }));
  await user.click(screen.getByRole("button", { name: "Take payment" }));
  await user.click(await screen.findByRole("button", { name: "Finish sale" }));
  await screen.findByText("RCPT-000001 is sold.");
  expect(sent(sellPath).clientReference).not.toBe(first.clientReference);
});

it("sets a sale aside for the next customer and takes one back at today's price", async () => {
  const user = userEvent.setup();
  const heldPath = "GET /api/v1/pos/shifts/s1/held";
  const line = { pack: null, taxCode: "V16", priceChanged: false };
  const parked = {
    id: "h1",
    tillCode: "T2",
    note: "Red jacket",
    status: "Held",
    heldAt: "2026-12-24T07:30:00Z",
    heldBy: "ben",
    lines: [
      { ...line, itemCode: "SODA", quantity: 2, unitPrice: 50 },
      { ...line, itemCode: "GHOST", quantity: 1, unitPrice: 10 },
    ],
  };
  let gone = false;
  const base = setup["GET /api/v1/pos/tills/T1/catalog"];
  answers({
    ...setup,
    "GET /api/v1/pos/tills/T1/catalog": { ...base, items: [bread, { ...soda, price: 60, taxCode: "V16" }] },
    [shiftsPath]: [shift],
    [heldPath]: () => (gone ? [] : [parked]),
    "POST /api/v1/pos/shifts/s1/held": { ...parked, id: "h2" },
    "POST /api/v1/pos/shifts/s1/held/h1/recall": { ...parked, status: "Recalled" },
    "POST /api/v1/pos/shifts/s1/held/h1/discard": () => {
      gone = true;
      return { ...parked, status: "Discarded" };
    },
  });
  show(<TillScreen />);
  await user.click(await screen.findByRole("button", { name: /^Soda/ }));

  // With something in the basket none can be taken back: hold it first.
  await user.click(await screen.findByRole("button", { name: "Held sales: 1" }));
  let dialog = await screen.findByRole("dialog", { name: "Held sales" });
  expect(dialog).toHaveTextContent("Finish or hold the sale in the basket");
  expect(dialog).toHaveTextContent("120.00"); // 2 at today's 60, not the 50 of then
  expect(within(dialog).getByRole("button", { name: "Take back" })).toBeDisabled();
  await user.keyboard("{Escape}");

  await user.click(screen.getByRole("button", { name: "Hold" }));
  dialog = await screen.findByRole("dialog", { name: "Hold this sale" });
  await user.type(within(dialog).getByRole("textbox"), "Blue cap");
  await user.click(within(dialog).getByRole("button", { name: "Hold" }));
  await screen.findByText("The basket is empty");
  await waitFor(() => expect(screen.getByRole("searchbox")).toHaveFocus()); // the next scan must land there
  expect(sent("POST /api/v1/pos/shifts/s1/held")).toEqual({
    clientReference: expect.stringMatching(/^web-/),
    note: "Blue cap",
    lines: [
      { itemCode: "SODA", pack: null, quantity: 1, unitPrice: 60, taxCode: "V16", priceChanged: false },
    ],
  });

  await user.click(screen.getByRole("button", { name: "Held sales: 1" }));
  await user.click(await screen.findByRole("button", { name: "Take back" }));
  await screen.findByText("No longer sold here, so left out: GHOST");
  expect(screen.getByRole("region", { name: "Basket" })).toHaveTextContent("Total120.00");
  await user.click(screen.getByRole("button", { name: /^Remove/ }));

  await user.click(screen.getByRole("button", { name: "Held sales: 1" }));
  await user.click(await screen.findByRole("button", { name: "Discard" }));
  dialog = await screen.findByRole("dialog", { name: "Discard this held sale?" });
  await user.click(within(dialog).getByRole("button", { name: "Discard" }));
  await screen.findByText("No sale is held.");
});

it("keeps a price the cashier chose only for those who may choose one", () => {
  const item = { ...soda, price: 60, taxCode: "V16" };
  const held = toHeld([{ item, pack: null, quantity: "2", price: "55", taxCode: "V16" }]);
  expect(held[0]).toMatchObject({ unitPrice: 55, priceChanged: true });
  expect(recall(held, [item], true).lines[0]?.price).toBe("55.00");
  expect(recall(held, [item], false).lines[0]?.price).toBe("60.00");
  expect(recall(held, [soda], false).lines[0]?.price).toBe("55.00"); // no fixed price any more
  expect(
    recall(
      held.map((h) => ({ ...h, pack: "Crate" })),
      [item],
      true,
    ).missing,
  ).toEqual(["SODA Crate"]);
});

it("sells by pack: a scanned crate, the price kept, units counted against the stock", async () => {
  const user = userEvent.setup();
  const beer = {
    ...unpriced,
    code: "BEER",
    name: "Beer 500ml",
    unit: "btl",
    quantity: 30,
    lastPrice: 200,
    lastTaxCode: "V16",
    group: "Drinks",
    price: 250,
    taxCode: "V16",
    barcodes: ["616001"],
    packs: [
      { name: "Six", quantity: 6, price: 1500, barcodes: [] },
      { name: "Crate", quantity: 25, price: 5500, barcodes: ["616025"] },
    ],
  };
  answers({
    ...setup,
    "GET /api/v1/pos/tills/T1/catalog": { items: [bread, beer], taxCodes: [], offers: [], utcOffset: 180 },
    [shiftsPath]: [shift],
    [sellPath]: sale,
  });
  show(<TillScreen />);
  const search = await screen.findByRole("searchbox");
  const basket = screen.getByRole("region", { name: "Basket" });
  await user.type(search, "616025{Enter}");
  expect(basket).toHaveTextContent("Beer 500ml, Crate of 25");
  expect(basket).toHaveTextContent("Total5,500.00");
  expect(screen.queryByLabelText(/^Price of Beer/)).toBeNull(); // the price is fixed, and this cashier may not change it
  await user.type(search, "616001{Enter}616001{Enter}");
  expect(basket).toHaveTextContent("Total6,000.00");
  expect(basket).not.toHaveTextContent("Only 30");
  const oneMore = screen.getByRole("button", { name: "One more: Beer 500ml" });
  for (let i = 0; i < 4; i++) await user.click(oneMore);
  expect(basket).toHaveTextContent("Only 30"); // a crate and six bottles are 31
  const oneLess = screen.getByRole("button", { name: "One less: Beer 500ml" });
  for (let i = 0; i < 4; i++) await user.click(oneLess);

  // Two bottles become two sixes; then the crate becomes one more six.
  const what = () => screen.getAllByRole("combobox", { name: "What is sold of Beer 500ml" });
  await user.selectOptions(what()[1] as HTMLElement, "Six");
  expect(basket).toHaveTextContent("Total8,500.00");
  await user.selectOptions(what()[0] as HTMLElement, "Six");
  expect(what()).toHaveLength(1);
  expect(basket).toHaveTextContent("Total4,500.00");
  await user.selectOptions(what()[0] as HTMLElement, "Crate");
  expect(basket).toHaveTextContent("Only 30"); // three crates are 75 bottles

  await user.click(screen.getByRole("button", { name: "Take payment" }));
  await user.click(await screen.findByRole("button", { name: "Finish sale" }));
  await waitFor(() =>
    expect(sent(sellPath).lines).toEqual([
      {
        itemCode: "BEER",
        pack: "Crate",
        description: "Beer 500ml, Crate of 25",
        quantity: 3,
        unitPrice: 5500,
        taxCode: "V16",
      },
    ]),
  );
});

it("shows one group at a time, and lets some people change a fixed price", async () => {
  const user = userEvent.setup();
  permissions.push("pos.prices.change");
  answers({
    ...setup,
    "GET /api/v1/pos/tills/T1/catalog": {
      items: [bread, { ...soda, group: "Drinks", price: 60, taxCode: "V16" }],
      taxCodes: [],
      offers: [],
      utcOffset: 180,
    },
    [shiftsPath]: [shift],
  });
  show(<TillScreen />);
  await user.click(await screen.findByRole("button", { name: "Drinks" }));
  expect(screen.queryByRole("button", { name: /^Bread/ })).toBeNull();
  await user.type(screen.getByRole("searchbox"), "bread"); // a search still looks everywhere
  expect(screen.getByRole("button", { name: /^Bread/ })).toBeVisible();
  await user.clear(screen.getByRole("searchbox"));
  await user.click(screen.getByRole("button", { name: /^Soda/ }));
  expect(screen.getByLabelText("Price of Soda 500ml, with tax")).toHaveValue("60.00");
});

it("splits a payment, and refuses change without cash", async () => {
  const user = userEvent.setup();
  answers({ ...setup, [shiftsPath]: [shift], [sellPath]: sale });
  show(<TillScreen />);
  await user.click(await screen.findByRole("button", { name: /^Soda/ }));
  await user.click(screen.getByRole("button", { name: "Take payment" }));
  const dialog = await screen.findByRole("dialog");
  const finish = within(dialog).getByRole("button", { name: "Finish sale" });
  expect(within(dialog).queryByRole("option", { name: "Old card machine" })).toBeNull();
  await user.selectOptions(within(dialog).getByLabelText(/^Paid by/), "MPESA");
  const amount = within(dialog).getByLabelText(/^Amount paid/);
  await user.clear(amount);
  await user.type(amount, "70");
  expect(finish).toBeDisabled();
  expect(dialog).toHaveTextContent("Change can only be given from cash");
  await user.clear(amount);
  await user.type(amount, "30");
  await user.type(within(dialog).getByLabelText("Reference"), "QX12AB");
  expect(finish).toBeDisabled();
  await user.click(within(dialog).getByRole("button", { name: "Pay the rest another way" }));
  await user.click(finish);
  await waitFor(() => expect(calls()).toContain(sellPath));
  expect(sent(sellPath).payments).toEqual([
    { methodCode: "MPESA", amount: 30, reference: "QX12AB" },
    { methodCode: "CASH", amount: 28, reference: null },
  ]);
});

it("closes a shift by counting, without saying what should be there", async () => {
  const user = userEvent.setup();
  let now = shift;
  answers({
    "GET /api/v1/pos/shifts/s1": () => now,
    "GET /api/v1/pos/shifts/s1/sales": [sale],
    "POST /api/v1/pos/shifts/s1/close": () => {
      now = {
        ...shift,
        status: "Closed",
        closedAt: "2026-12-24T15:00:00Z",
        expectedCash: 1176,
        countedCash: 1170,
        variance: -6,
        postingError: "Stock: not enough SODA",
      };
      return now;
    },
    "POST /api/v1/pos/shifts/s1/post": () => {
      now = { ...now, posted: true, postingError: null, journalNumber: 12, stockIssueNumber: "SI-000004" };
      return now;
    },
  });
  permissions.push("pos.posting.retry");
  show(<ShiftScreen />);
  await user.click(await screen.findByRole("button", { name: "Close shift" }));
  const dialog = await screen.findByRole("dialog");
  expect(dialog).not.toHaveTextContent("1,176");
  await user.type(within(dialog).getByLabelText(/^Cash counted/), "1,170");
  await user.click(within(dialog).getByRole("button", { name: "Close shift" }));
  await screen.findByText("Stock: not enough SODA");
  expect(sent("POST /api/v1/pos/shifts/s1/close")).toEqual({ countedCash: 1170, note: null });
  expect(screen.getByText("6.00 short")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Close shift" })).toBeNull();

  await user.click(screen.getByRole("button", { name: "Post again" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Post again" }));
  await screen.findByText("SI-000004");
  expect(screen.queryByText("Stock: not enough SODA")).toBeNull();
});

const safe = {
  code: "SAFE",
  name: "To the safe",
  direction: "Out" as const,
  accountCode: "1015",
  limit: null,
  isActive: true,
};
const tea = { ...safe, code: "TEA", name: "Milk for the tea", accountCode: "5300", limit: 500 };
const drop = {
  id: "m1",
  reasonCode: "TEA",
  reason: "Milk for the tea",
  direction: "Out" as const,
  amount: 120,
  note: "Slip 7",
  voidReason: null,
  at: "2026-12-24T08:00:00Z",
  by: "ann",
};
const movesPath = "/api/v1/pos/shifts/s1/cash-movements";

it("takes cash out of the drawer for a reason, and is ready for the next scan", async () => {
  const user = userEvent.setup();
  answers({
    ...setup,
    [shiftsPath]: [shift],
    "GET /api/v1/pos/cash-reasons": [safe, tea, { ...safe, code: "OLD", name: "Old", isActive: false }],
    [`POST ${movesPath}`]: drop,
  });
  show(<TillScreen />);
  await user.click(await screen.findByRole("button", { name: "Cash in or out" }));
  const dialog = await screen.findByRole("dialog", { name: "Cash in or out" });
  await within(dialog).findByRole("option", { name: "To the safe" });
  expect(within(dialog).queryByRole("option", { name: "Old" })).toBeNull();
  await user.selectOptions(within(dialog).getByRole("combobox"), "TEA");
  expect(within(dialog).getByText("At most 500.00 at one time.")).toBeInTheDocument();
  await user.type(within(dialog).getByLabelText(/^Amount/), "120");
  await user.click(within(dialog).getByRole("button", { name: "Record" }));
  await waitFor(() =>
    expect(sent(`POST ${movesPath}`)).toMatchObject({ reasonCode: "TEA", amount: 120, note: null }),
  );
  expect(await screen.findByText("120.00 out: Milk for the tea.")).toBeInTheDocument();
  await waitFor(() => expect(screen.getByRole("searchbox")).toHaveFocus());

  // A basket would be lost with the shift.
  await user.click(screen.getByRole("button", { name: /^Bread/ }));
  await user.click(screen.getByRole("button", { name: "Count later" }));
  expect(await screen.findByText("Finish, hold or empty the basket first.")).toBeInTheDocument();
  expect(screen.queryByRole("dialog")).toBeNull();
});

it("shows what went in and out of the drawer, and voids a mistake", async () => {
  const user = userEvent.setup();
  permissions.push("pos.sales.void");
  answers({
    "GET /api/v1/pos/shifts/s1": { ...shift, cashOut: 120 },
    "GET /api/v1/pos/shifts/s1/sales": [],
    [`GET ${movesPath}`]: [drop, { ...drop, id: "m2", amount: 900, voidReason: "Typed wrong" }],
    [`POST ${movesPath}/m1/void`]: { ...drop, voidReason: "Twice" },
  });
  show(<ShiftScreen />);
  const table = within(await screen.findByRole("table", { name: "Cash in and out" }));
  expect(table.getByText("Typed wrong")).toBeInTheDocument();
  await user.click(table.getByRole("button", { name: "Void Milk for the tea 120.00" }));
  const dialog = await screen.findByRole("dialog", { name: "Void Milk for the tea, 120.00?" });
  await user.type(within(dialog).getByRole("textbox"), "Twice");
  await user.click(within(dialog).getByRole("button", { name: "Void" }));
  await waitFor(() => expect(sent(`POST ${movesPath}/m1/void`)).toEqual({ reason: "Twice" }));
});

it("adds a reason for cash in or out", async () => {
  const user = userEvent.setup();
  answers({
    "GET /api/v1/pos/cash-reasons": [safe],
    "GET /api/v1/inv/accounts": [{ code: "5300", name: "Staff welfare", type: "Expense" }],
    "POST /api/v1/pos/cash-reasons": tea,
  });
  show(<CashReasonsScreen />);
  const table = within(await screen.findByRole("table", { name: "Cash in and out" }));
  expect(table.getByText("Any amount")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "New reason" }));
  const dialog = await screen.findByRole("dialog", { name: "New reason" });
  await user.type(within(dialog).getByLabelText(/^Name/), "Milk for the tea");
  await user.type(within(dialog).getByLabelText(/^Code/), "tea");
  await pick(user, within(dialog).getByLabelText(/^Account/), "welfare");
  await user.type(within(dialog).getByLabelText(/^At most/), "500");
  await user.click(within(dialog).getByRole("button", { name: "Save reason" }));
  await waitFor(() =>
    expect(sent("POST /api/v1/pos/cash-reasons")).toEqual({
      code: "TEA",
      name: "Milk for the tea",
      direction: "Out",
      accountCode: "5300",
      limit: 500,
    }),
  );
});

it("frees the till now and has the drawer counted later", async () => {
  const user = userEvent.setup();
  const counting = {
    ...shift,
    status: "Counting" as const,
    endedAt: "2026-12-24T15:00:00Z",
    grossSales: null,
  };
  let now: Shift = shift;
  answers({
    ...setup,
    [shiftsPath]: () => [now],
    "GET /api/v1/pos/shifts/s1": () => now,
    "GET /api/v1/pos/shifts/s1/sales": [sale],
    "POST /api/v1/pos/shifts/s1/end-selling": () => {
      now = counting;
      return now;
    },
  });
  show(<TillScreen />);
  await user.click(await screen.findByRole("button", { name: "Count later" }));
  const dialog = await screen.findByRole("dialog", { name: "Free till T1 and count later?" });
  await user.click(within(dialog).getByRole("button", { name: "Count later" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/pos/shifts/s1"));

  cleanup();
  permissions.push("pos.sales.void");
  show(<ShiftScreen />);
  expect(await screen.findByText("To count")).toBeInTheDocument();
  expect(screen.getByText("Selling ended")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Count later" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Count the drawer" }));
  expect(await screen.findByRole("dialog", { name: "Close SHIFT-000001?" })).toBeInTheDocument();
});

it("voids a sale with a reason, only for those who may and while the shift is open", async () => {
  const user = userEvent.setup();
  answers({
    "GET /api/v1/pos/shifts/s1": shift,
    "GET /api/v1/pos/shifts/s1/sales": [sale],
    "POST /api/v1/pos/sales/r1/void": { ...sale, status: "Voided" },
  });
  const { unmount } = show(<ShiftScreen />);
  const receipt = async () => {
    await user.click(within(await screen.findByRole("table")).getByText("RCPT-000001"));
    return screen.findByRole("dialog");
  };
  expect(await receipt()).toHaveTextContent("Soda 500ml2 × 58.00116.00");
  expect(screen.queryByRole("button", { name: "Void sale" })).toBeNull();
  unmount();

  permissions.push("pos.sales.void");
  show(<ShiftScreen />);
  await receipt();
  await user.click(screen.getByRole("button", { name: "Void sale" }));
  await user.type(await screen.findByLabelText(/^Reason/), "Wrong item");
  await user.click(screen.getByRole("button", { name: "Void sale" }));
  await waitFor(() => expect(sent("POST /api/v1/pos/sales/r1/void")).toEqual({ reason: "Wrong item" }));
});

it("lists shifts and picks out those that were short or not posted", async () => {
  const user = userEvent.setup();
  const closed = { ...shift, status: "Closed" as const, closedAt: "2026-12-24T15:00:00Z", posted: true };
  answers({
    [shiftsPath]: [
      { ...shift, id: "a", number: "SHIFT-000003" },
      { ...closed, id: "b", number: "SHIFT-000002", variance: -6 },
      { ...closed, id: "c", number: "SHIFT-000001", variance: 0, posted: false, postingError: "x" },
    ],
  });
  show(<ShiftsScreen />);
  const table = await screen.findByRole("table");
  const numbers = () =>
    within(table)
      .queryAllByText(/^SHIFT-/)
      .map((n) => n.textContent);
  expect(numbers()).toHaveLength(3);
  await user.selectOptions(screen.getByLabelText("Show"), "difference");
  expect(numbers()).toEqual(["SHIFT-000002"]);
  await user.selectOptions(screen.getByLabelText("Show"), "refused");
  expect(numbers()).toEqual(["SHIFT-000001"]);
  await user.click(within(table).getByText("SHIFT-000001"));
  expect(open).toHaveBeenCalledWith("/pos/shifts/c");
});

it("adds a till and switches one off", async () => {
  const user = userEvent.setup();
  answers({
    ...setup,
    "POST /api/v1/pos/tills": { ...till, name: "Back till" },
    "POST /api/v1/pos/tills/T1/active": { ...till, isActive: false },
  });
  show(<TillsScreen />);
  await within(await screen.findByRole("table")).findByText("Shop floor");
  await user.click(screen.getByRole("button", { name: "New till" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^Name/), "Back till");
  await user.type(within(dialog).getByLabelText(/^Code/), "t2");
  await pick(user, within(dialog).getByLabelText(/^Sells from/), "shop");
  const account = within(dialog).getByLabelText(/^Cash account/);
  await user.click(account);
  expect(screen.queryByRole("option", { name: /Shop sales/ })).toBeNull(); // assets only
  await user.keyboard("1030{Enter}");
  await user.click(within(dialog).getByRole("button", { name: "Save till" }));
  await waitFor(() =>
    expect(sent("POST /api/v1/pos/tills")).toEqual({
      code: "T2",
      name: "Back till",
      warehouseCode: "SHOP",
      cashAccountCode: "1030",
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(within(screen.getByRole("table")).getByRole("button", { name: /^Deactivate\s*Till 1/ }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Deactivate" }));
  await waitFor(() => expect(sent("POST /api/v1/pos/tills/T1/active")).toEqual({ isActive: false }));
});

it("asks for an account for every payment method but cash", async () => {
  const user = userEvent.setup();
  answers({ ...setup, "POST /api/v1/pos/payment-methods": methods[0] });
  show(<PaymentMethodsScreen />);
  await user.click(await screen.findByRole("button", { name: "New payment method" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^Name/), "Cash");
  await user.type(within(dialog).getByLabelText(/^Code/), "cash2");
  const save = within(dialog).getByRole("button", { name: "Save payment method" });
  expect(save).toBeDisabled();
  await user.selectOptions(within(dialog).getByLabelText(/^Type/), "Cash");
  expect(within(dialog).queryByLabelText(/^Account/)).toBeNull();
  await user.click(save);
  await waitFor(() =>
    expect(sent("POST /api/v1/pos/payment-methods")).toEqual({
      code: "CASH2",
      name: "Cash",
      kind: "Cash",
      accountCode: null,
    }),
  );
});

it("shows a cashier no sums before the drawer is counted", async () => {
  answers({
    "GET /api/v1/pos/shifts/s1": {
      ...shift,
      grossSales: null,
      taxTotal: null,
      cashTaken: null,
      payments: [],
    },
    "GET /api/v1/pos/shifts/s1/sales": [],
  });
  show(<ShiftScreen />);
  expect(await screen.findByText("What was sold is shown when the drawer has been counted.")).toBeVisible();
});

it("takes offers off by itself, but not off a price the cashier changed, and says so when the server found another total", async () => {
  const user = userEvent.setup({ delay: null });
  permissions.push("pos.prices.change");
  const crisps = { ...unpriced, code: "CRISPS", name: "Crisps", unit: "pc", quantity: 20 };
  const priced = {
    ...crisps,
    groupCode: "SNACKS",
    group: "Snacks",
    price: 50,
    lastPrice: 50,
    lastTaxCode: null,
  };
  const three = {
    code: "OFF-000001",
    name: "Three for 100",
    kind: "SetPrice",
    value: 100,
    quantity: 3,
    freeQuantity: null,
    items: [],
    groups: ["SNACKS"],
    from: null,
    to: null,
  };
  const over = { ...three, code: "OFF-000000", name: "Long ago", value: 1, to: "00:00:00" };
  const line = {
    ...sale.lines[0],
    itemCode: "CRISPS",
    description: "Crisps",
    quantity: 3,
    unitPrice: 50,
    gross: 90,
    discount: 60,
    offerCode: "OFF-000002",
    offerName: "Three for 90",
  };
  answers({
    ...setup,
    "GET /api/v1/pos/tills/T1/catalog": {
      items: [priced],
      taxCodes: [],
      offers: [three, over],
      utcOffset: 180,
    },
    [shiftsPath]: [shift],
    [sellPath]: { ...sale, total: 90, change: 10, lines: [line] },
  });
  show(<TillScreen />);
  const search = await screen.findByRole("searchbox");
  const basket = screen.getByRole("region", { name: "Basket" });
  await user.type(search, "crisps{Enter}crisps{Enter}");
  expect(basket).toHaveTextContent("Total100.00");
  expect(basket).not.toHaveTextContent("Offers take off");
  await user.type(search, "crisps{Enter}");
  expect(basket).toHaveTextContent("Three for 100 −50.00");
  expect(basket).toHaveTextContent("Offers take off50.00Total100.00");

  const price = screen.getByLabelText("Price of Crisps, with tax");
  await user.clear(price);
  await user.type(price, "49");
  expect(basket).toHaveTextContent("Total147.00");
  await user.clear(price);
  await user.type(price, "50");
  await user.click(screen.getByRole("button", { name: "Take payment" }));
  await user.click(await screen.findByRole("button", { name: "Finish sale" }));
  const receipt = await screen.findByRole("dialog", { name: "Change: 10.00" });
  expect(receipt).toHaveTextContent("because an offer began or ended");
  expect(receipt).toHaveTextContent("Three for 90 −60.00");
});
