// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import ArrivalScreen from "./arrival";
import BatchScreen from "./batch";
import BatchesScreen from "./batches";
import StockDocumentScreen from "./document";
import { CorrectStockScreen, CountStock, IssueStock, MoveStock, ReceiveStock } from "./document-new";
import StockDocumentsScreen from "./documents";
import ItemScreen from "./item";
import ItemGroupsScreen from "./item-groups";
import ItemsScreen from "./items";
import OnTheWayScreen from "./on-the-way";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann", access: { permissions: new Set(permissions) } }),
  useScreenTab: () => ({ params, setTitle: () => {}, setUnsaved: () => {}, close: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const paper = {
  id: "i1",
  code: "PAPER",
  name: "Printing paper",
  unit: "ream",
  inventoryAccountCode: "1200",
  adjustmentAccountCode: "5900",
  reorderLevel: 10,
  groupCode: null as string | null,
  price: null as number | null,
  taxCode: null as string | null,
  barcodes: [] as string[],
  packs: [],
  tracksBatches: false,
  isActive: true,
};
const ink = { ...paper, id: "i2", code: "INK", name: "Ink", unit: "pc" };
const balance = {
  itemCode: "PAPER",
  itemName: "Printing paper",
  unit: "ream",
  warehouseCode: "MAIN",
  quantity: 40,
  value: 18000,
  averageCost: 450,
  lastMoveDate: "2026-12-01",
  reserved: 0,
};
const document = {
  id: "d1",
  number: "SC-000001",
  kind: "Count",
  date: "2026-12-23",
  warehouseCode: "MAIN",
  toWarehouseCode: null,
  contraAccountCode: null,
  reference: null,
  notes: null,
  totalValue: null as number | null,
  status: "Pending",
  journalId: null,
  postedAt: null as string | null,
  postingError: null as string | null,
  party: null as string | null,
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "bob",
  createdAt: "2026-12-23T08:00:00Z",
  lines: [
    {
      itemId: "i1",
      itemCode: "PAPER",
      quantity: 38,
      unitCost: null,
      quantityChange: null as number | null,
      value: null as number | null,
      batches: [] as { batch: string; expiryDate: string | null; quantity: number }[],
    },
  ],
};
const milk = { ...paper, id: "i4", code: "MILK", name: "Milk", unit: "pkt", tracksBatches: true };
const soon = {
  itemCode: "MILK",
  itemName: "Milk",
  unit: "pkt",
  batch: "A1",
  expiryDate: "2027-01-05",
  daysLeft: 6,
  warehouseCode: "MAIN",
  quantity: 10,
  value: 500,
};
const gone = { ...soon, batch: "A0", expiryDate: "2026-12-20", daysLeft: -10, quantity: 2, value: 100 };
const lists = {
  "GET /api/v1/inv/items": [paper, ink, { ...paper, id: "i3", code: "OLD", name: "Old", isActive: false }],
  "GET /api/v1/inv/item-groups": [],
  "GET /api/v1/inv/warehouses": [
    { id: "w1", code: "MAIN", name: "Main store", isActive: true },
    { id: "w2", code: "SHOP", name: "Shop floor", isActive: true },
    { id: "w3", code: "IN-TRANSIT", name: "On the way", isActive: true, isTransit: true },
  ],
  "GET /api/v1/inv/accounts": [
    { code: "1200", name: "Inventory", type: "Asset" },
    { code: "2100", name: "Payables", type: "Liability" },
    { code: "5900", name: "Stock adjustments", type: "Expense" },
  ],
  "GET /api/v1/inv/balances": [balance],
};
const create = "POST /api/v1/inv/stock-documents";
const item = (i = 0) => screen.getAllByRole("combobox", { name: /^Item/ })[i] as HTMLElement;
const field = (name: RegExp, i = 0) => screen.getAllByRole("textbox", { name })[i] as HTMLElement;

beforeEach(() => {
  permissions = [];
  params = {};
  open.mockReset();
});

it("receives stock at a cost, against an account a receipt may use", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [create]: { ...document, kind: "Receipt" } });
  show(<ReceiveStock />);
  await pick(user, await screen.findByRole("combobox", { name: /^Warehouse/ }), "main");
  await user.click(screen.getByRole("combobox", { name: /Paid from or owed to/ }));
  await waitFor(() => expect(screen.getByRole("option", { name: /Payables/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Stock adjustments/ })).toBeNull();
  await user.keyboard("payables{Enter}");
  await pick(user, item(), "paper");
  await user.type(field(/^Quantity/), "20");
  await user.type(field(/^Unit cost/), "1,000.50");
  expect(screen.getAllByText("20,010.00")).toHaveLength(2); // the line and the total
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/inv/stock-documents/d1"));
  expect(sent(create)).toMatchObject({
    kind: "Receipt",
    warehouseCode: "MAIN",
    toWarehouseCode: null,
    contraAccountCode: "2100",
    lines: [{ itemCode: "PAPER", quantity: 20, unitCost: 1000.5 }],
  });
});

it("warns when more is issued than is there, and never offers an item twice", async () => {
  const user = userEvent.setup();
  answers(lists);
  show(<IssueStock />);
  await pick(user, await screen.findByRole("combobox", { name: /^Warehouse/ }), "main");
  await pick(user, item(), "paper");
  expect(await screen.findByText("40 ream")).toBeVisible();
  await user.type(field(/^Quantity/), "41");
  expect(screen.getByText("Only 40 here")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Add line" }));
  await user.click(item(1));
  await waitFor(() => expect(screen.getByRole("option", { name: /Ink/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Printing paper|Old/ })).toBeNull();
});

it("moves stock to another warehouse, without cost or account", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [create]: { ...document, kind: "Transfer" } });
  show(<MoveStock />);
  await pick(user, await screen.findByRole("combobox", { name: /From warehouse/ }), "main");
  await user.click(screen.getByRole("combobox", { name: /To warehouse/ }));
  await waitFor(() => expect(screen.getByRole("option", { name: /Shop floor/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Main store/ })).toBeNull();
  expect(screen.queryByRole("option", { name: /On the way/ })).toBeNull(); // the system's own
  await user.keyboard("shop{Enter}");
  await pick(user, item(), "paper");
  await user.type(field(/^Quantity/), "5");
  await user.selectOptions(screen.getByRole("combobox", { name: /They arrive/ }), "later");
  await user.click(screen.getByRole("button", { name: "Save transfer" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent(create)).toMatchObject({
    toWarehouseCode: "SHOP",
    contraAccountCode: null,
    travels: true,
    lines: [{ itemCode: "PAPER", quantity: 5, unitCost: null }],
  });
});

it("counts: lists what should be there, shows the difference, asks a cost only for what was not there", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [create]: document });
  show(<CountStock />);
  await pick(user, await screen.findByRole("combobox", { name: /^Warehouse/ }), "main");
  await waitFor(() => expect(screen.getByRole("button", { name: /List everything/ })).toBeEnabled());
  await user.click(screen.getByRole("button", { name: /List everything/ }));
  expect(item()).toHaveTextContent("Printing paper");
  await user.type(field(/^Counted/), "38");
  expect(screen.getByText("-2")).toBeVisible();
  expect(screen.queryByRole("textbox", { name: /Unit cost/ })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Add line" }));
  await pick(user, item(1), "ink");
  await user.type(field(/^Counted/, 1), "3");
  expect(screen.getByText("+3")).toBeVisible();
  await user.type(field(/^Unit cost/), "900");
  await user.click(screen.getByRole("button", { name: "Save count" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent(create).lines).toEqual([
    { itemCode: "PAPER", quantity: 38, unitCost: null, batches: [] },
    { itemCode: "INK", quantity: 3, unitCost: 900, batches: [] },
  ]);
});

it("approves a count; when the ledger refuses, shows why and posts again", async () => {
  const user = userEvent.setup();
  permissions = ["inv.documents.approve"];
  params = { id: "d1" };
  let now = document;
  answers({
    ...lists,
    "GET /api/v1/inv/stock-documents/d1": () => now,
    "POST /api/v1/inv/stock-documents/d1/approve": () => {
      now = { ...document, status: "Approved", postingError: "The period is closed." };
      return now;
    },
    "POST /api/v1/inv/stock-documents/d1/post": () => {
      const [line] = document.lines;
      now = {
        ...now,
        postedAt: "2026-12-23T09:00:00Z",
        postingError: null,
        totalValue: 900,
        lines: line ? [{ ...line, quantityChange: -2, value: 900 }] : [],
      };
      return now;
    },
  });
  show(<StockDocumentScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Approve" }));
  expect(await screen.findByText("The period is closed.")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Post again" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Post again" }));
  expect(await screen.findByText("Posted")).toBeVisible();
  expect(within(screen.getByRole("table")).getByText("-2")).toBeVisible();
  expect(screen.getAllByText("-900.00").length).toBeGreaterThan(1); // missing stock takes value away
});

it("offers only the kinds of document the user may make", async () => {
  const user = userEvent.setup();
  permissions = ["inv.counts.edit"];
  answers({ ...lists, "GET /api/v1/inv/stock-documents": [document] });
  show(<StockDocumentsScreen />);
  await user.click(await screen.findByRole("button", { name: "New document" }));
  expect(await screen.findAllByRole("menuitem")).toHaveLength(1);
  await user.click(screen.getByRole("menuitem", { name: "Count stock" }));
  expect(open).toHaveBeenCalledWith("/inv/stock-documents/new/count");
});

it("adds an item; its page shows the stock card, and its accounts stay while there is stock", async () => {
  const user = userEvent.setup();
  permissions = ["inv.setup.edit"];
  params = { code: "PAPER" };
  answers({
    ...lists,
    "POST /api/v1/inv/items": ink,
    "GET /api/v1/inv/items/PAPER/moves": [
      {
        date: "2026-12-01",
        documentId: "d0",
        documentNumber: "SR-000002",
        kind: "Receipt",
        warehouseCode: "MAIN",
        quantity: 40,
        value: 18000,
        quantityAfter: 40,
        valueAfter: 18000,
      },
    ],
  });
  const list = show(<ItemsScreen />);
  await user.click(await screen.findByRole("button", { name: "New item" }));
  const dialog = within(await screen.findByRole("dialog"));
  await user.type(dialog.getByLabelText(/^Name/), "Ink");
  await user.type(dialog.getByLabelText(/^Code/), "ink");
  await user.type(dialog.getByLabelText(/^Unit/), "pc");
  await pick(user, dialog.getByRole("combobox", { name: /Inventory account/ }), "inventory");
  await pick(user, dialog.getByRole("combobox", { name: /Adjustment account/ }), "adjust");
  await user.click(dialog.getByRole("button", { name: "Save item" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/inv/items/INK"));
  expect(sent("POST /api/v1/inv/items")).toMatchObject({ code: "INK", reorderLevel: null });
  list.unmount();

  show(<ItemScreen />);
  await user.click(await screen.findByRole("button", { name: "SR-000002" }));
  expect(open).toHaveBeenCalledWith("/inv/stock-documents/d0");
  expect(calls().some((c) => /moves\?start=\d{4}-\d\d-\d\d$/.test(c))).toBe(true);
  expect(await screen.findByText("40 ream")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Edit" }));
  expect(await screen.findByText(/accounts cannot change while/)).toBeVisible();
});

it("sets how an item is sold, and adds a group", async () => {
  const user = userEvent.setup();
  permissions = ["inv.setup.edit"];
  params = { code: "PAPER" };
  const office = { id: "g1", code: "OFFICE", name: "Office", isActive: true };
  answers({
    ...lists,
    "GET /api/v1/inv/items/PAPER/moves": [],
    "GET /api/v1/inv/item-groups": [
      office,
      { ...office, id: "g2", code: "GONE", name: "Gone", isActive: false },
    ],
    "GET /api/v1/inv/tax-codes": [{ code: "V16", name: "VAT 16%", rate: 16 }],
    "PUT /api/v1/inv/items/PAPER/selling": paper,
    "POST /api/v1/inv/item-groups": office,
  });
  const page = show(<ItemScreen />);
  expect(await screen.findByText("No fixed price: the cashier types it.")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Change price and packs" }));
  const dialog = within(await screen.findByRole("dialog"));
  await dialog.findByRole("option", { name: "VAT 16%" });
  expect(dialog.queryByRole("option", { name: "Gone" })).toBeNull();
  await user.selectOptions(dialog.getByLabelText("Group"), "OFFICE");
  await user.type(dialog.getByLabelText(/^Price of one ream/), "650");
  await user.selectOptions(dialog.getByLabelText("Tax"), "V16");
  await user.type(dialog.getByLabelText("Barcodes"), "616001{Enter}616002{Enter}");
  await user.click(dialog.getByRole("button", { name: "Add a pack" }));
  await user.type(dialog.getByLabelText(/^Name/), "Box");
  await user.type(dialog.getByLabelText(/^Holds/), "5");
  await user.click(dialog.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent("PUT /api/v1/inv/items/PAPER/selling")).toEqual({
      groupCode: "OFFICE",
      price: 650,
      taxCode: "V16",
      barcodes: ["616001", "616002"],
      packs: [{ name: "Box", quantity: 5, price: null, barcodes: [] }],
    }),
  );
  page.unmount();

  show(<ItemGroupsScreen />);
  await user.click(await screen.findByRole("button", { name: "New item group" }));
  const add = within(await screen.findByRole("dialog"));
  await user.type(add.getByLabelText(/^Name/), "Office");
  await user.type(add.getByLabelText(/^Code/), "office");
  await user.click(add.getByRole("button", { name: "Save group" }));
  await waitFor(() =>
    expect(sent("POST /api/v1/inv/item-groups")).toEqual({ code: "OFFICE", name: "Office" }),
  );
});

it("corrects a count that waits, with the permission for counts", async () => {
  const user = userEvent.setup();
  params = { id: "d1" };
  permissions = ["inv.receipts.edit"];
  const path = "/api/v1/inv/stock-documents/d1";
  answers({ ...lists, [`GET ${path}`]: document, [`PUT ${path}`]: document });
  const other = show(<StockDocumentScreen />);
  await screen.findByRole("heading", { name: /SC-000001/ });
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
  other.unmount();
  permissions = ["inv.counts.edit"];
  const page = show(<StockDocumentScreen />);
  await user.click(await screen.findByRole("button", { name: "Correct" }));
  expect(open).toHaveBeenLastCalledWith("/inv/stock-documents/d1/correct");
  page.unmount();
  show(<CorrectStockScreen />);
  const counted = await screen.findByDisplayValue("38");
  await user.clear(counted);
  await user.type(counted, "39");
  await user.click(screen.getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/inv/stock-documents/d1"));
  expect(sent(`PUT ${path}`)).toMatchObject({
    kind: "Count",
    warehouseCode: "MAIN",
    lines: [{ itemCode: "PAPER", quantity: 39 }],
  });
});

const withMilk = {
  ...lists,
  "GET /api/v1/inv/items": [paper, milk],
  "GET /api/v1/inv/balances": [{ ...balance, itemCode: "MILK", itemName: "Milk", quantity: 12 }],
  "GET /api/v1/inv/batches": [gone, soon],
};

it("receives an item in batches: the one without a quantity is the rest", async () => {
  const user = userEvent.setup();
  answers({ ...withMilk, [create]: { ...document, kind: "Receipt" } });
  show(<ReceiveStock />);
  await pick(user, await screen.findByRole("combobox", { name: /^Warehouse/ }), "main");
  await pick(user, screen.getByRole("combobox", { name: /Paid from or owed to/ }), "payables");
  await pick(user, item(), "milk");
  await user.type(field(/^Quantity\W*$/), "20");
  await user.type(field(/^Unit cost/), "50");
  await user.type(field(/^Batch number: Milk 1/), "b7");
  await user.type(screen.getByLabelText(/^Expiry date: Milk 1/), "2027-03-31");
  await user.click(screen.getByRole("button", { name: "Add batch" }));
  await user.type(field(/^Batch number: Milk 2/), "b8");
  await user.type(field(/^Quantity: Milk 2/), "25");
  expect(screen.getByRole("status")).toHaveTextContent("The batches are 25 together, the line is 20.");
  await user.clear(field(/^Quantity: Milk 2/));
  await user.type(field(/^Quantity: Milk 2/), "8");
  expect(screen.queryByText(/The batches are/)).toBeNull();
  await user.click(screen.getByRole("button", { name: "Save receipt" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent(create).lines).toEqual([
    {
      itemCode: "MILK",
      quantity: 20,
      unitCost: 50,
      batches: [
        { batch: "B7", expiryDate: "2027-03-31", quantity: 12 },
        { batch: "B8", expiryDate: null, quantity: 8 },
      ],
    },
  ]);
});

it("issues what expires first by itself, or the batches that are chosen", async () => {
  const user = userEvent.setup();
  answers({ ...withMilk, [create]: { ...document, kind: "Issue" } });
  show(<IssueStock />);
  await pick(user, await screen.findByRole("combobox", { name: /^Warehouse/ }), "main");
  await pick(user, screen.getByRole("combobox", { name: /Charged to/ }), "adjust");
  await pick(user, item(), "milk");
  expect(await screen.findByText(/What expires first goes first/)).toBeVisible();
  const choose = await screen.findByRole("button", { name: "Choose the batches" });
  await waitFor(() => expect(choose).toBeEnabled());
  await user.click(choose);
  expect(screen.getByText(/Expires 20 Dec 2026 · 2 here/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Add batch" })).toBeNull();
  await user.type(field(/^Quantity: Milk 1/), "2");
  expect(field(/^Quantity\W*$/)).toHaveValue("2");
  await user.click(screen.getByRole("button", { name: "Save issue" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent(create).lines).toEqual([
    {
      itemCode: "MILK",
      quantity: 2,
      unitCost: null,
      batches: [{ batch: "A0", expiryDate: "2026-12-20", quantity: 2 }],
    },
  ]);
});

it("lists what expires first and traces a batch to who got it", async () => {
  const user = userEvent.setup();
  answers({
    ...withMilk,
    "GET /api/v1/inv/batch-moves": [
      {
        date: "2026-12-01",
        documentId: "d0",
        documentNumber: "SR-000002",
        kind: "Receipt",
        warehouseCode: "MAIN",
        quantity: 15,
        reference: "GRN-000004",
        party: "Highland Dairy",
      },
    ],
  });
  const list = show(<BatchesScreen />);
  expect(within(await screen.findByRole("table")).getByText("6 days left")).toBeVisible();
  await user.selectOptions(screen.getByLabelText("Expiry date"), "expired");
  await waitFor(() => expect(screen.queryByText("6 days left")).toBeNull());
  expect(calls().some((c) => c.includes("expiringInDays=0"))).toBe(true);
  await user.click(within(await screen.findByRole("table")).getByRole("button", { name: "Milk" }));
  expect(open).toHaveBeenCalledWith("/inv/batches/MILK/A0");
  list.unmount();

  params = { code: "MILK", batch: "A1" };
  show(<BatchScreen />);
  expect((await screen.findAllByText("Highland Dairy")).length).toBeGreaterThan(0);
  expect(await screen.findByText("10 pkt")).toBeVisible();
});

const wayLine = { unit: "pkt", arrived: 0, missing: 0, waiting: 0, batches: [] };
const onTheWay = {
  transferId: "t1",
  number: "ST-000004",
  date: "2026-12-20",
  warehouseCode: "MAIN",
  toWarehouseCode: "SHOP",
  reference: "KDA 123A",
  notes: null,
  value: 6750,
  lines: [
    { ...wayLine, itemCode: "PAPER", itemName: "Printing paper", sent: 40, left: 40 },
    {
      ...wayLine,
      itemCode: "MILK",
      itemName: "Milk",
      sent: 15,
      left: 15,
      batches: [
        { batch: "A", expiryDate: "2027-01-10", quantity: 10 },
        { batch: "B", expiryDate: "2027-02-10", quantity: 5 },
      ],
    },
  ],
  arrivals: [] as unknown[],
};
const arrive = "POST /api/v1/inv/arrivals";

it("lists what is on the way and opens it", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "GET /api/v1/inv/on-the-way": [onTheWay] });
  show(<OnTheWayScreen />);
  const table = within(await screen.findByRole("table"));
  expect(table.getByText("Printing paper: 40 pkt, Milk: 15 pkt")).toBeVisible();
  await waitFor(() => expect(table.getByText("Main store → Shop floor")).toBeVisible());
  await user.click(table.getByText("ST-000004"));
  expect(open).toHaveBeenCalledWith("/inv/on-the-way/t1");
});

it("receives a part, with what is missing, and names the batches", async () => {
  const user = userEvent.setup();
  permissions = ["inv.receipts.edit"];
  params = { id: "t1" };
  answers({ ...lists, "GET /api/v1/inv/on-the-way/t1": onTheWay, [arrive]: { ...document, id: "a1" } });
  show(<ArrivalScreen />);
  const save = await screen.findByRole("button", { name: "Save arrival" });
  expect(save).toBeDisabled(); // nothing typed
  const box = (name: RegExp) => screen.getByRole("textbox", { name });
  await user.type(box(/^Came in now: Printing paper/), "30");
  await user.type(box(/^Missing now: Printing paper/), "11");
  expect(screen.getByText("Only 40 to come")).toBeVisible();
  await user.clear(box(/^Missing now: Printing paper/));
  await user.type(box(/^Missing now: Printing paper/), "2");
  await user.click(screen.getByRole("button", { name: "Choose the batches" }));
  await user.type(box(/^Came in now: Milk B/), "4");
  await user.type(box(/^Missing now: Milk B/), "1");
  expect(box(/^Came in now: Milk$/)).toHaveValue("4");
  await user.click(save);
  await waitFor(() => expect(open).toHaveBeenCalledWith("/inv/stock-documents/a1"));
  expect(sent(arrive)).toMatchObject({
    transferId: "t1",
    warehouseCode: "SHOP",
    lines: [
      { itemCode: "PAPER", quantity: 30, missing: 2, batches: null },
      { itemCode: "MILK", quantity: 4, missing: 1, batches: [{ batch: "B", quantity: 4, missing: 1 }] },
    ],
  });
});

it("turns everything back in one go; who may not receive only looks", async () => {
  const user = userEvent.setup();
  permissions = ["inv.receipts.edit"];
  params = { id: "t1" };
  answers({ ...lists, "GET /api/v1/inv/on-the-way/t1": onTheWay, [arrive]: { ...document, id: "a1" } });
  const { unmount } = show(<ArrivalScreen />);
  await user.click(await screen.findByRole("button", { name: "Everything came in" }));
  await user.selectOptions(screen.getByRole("combobox", { name: /Into warehouse/ }), "MAIN");
  await user.click(screen.getByRole("button", { name: "Save arrival" }));
  await waitFor(() => expect(open).toHaveBeenCalled());
  expect(sent(arrive)).toMatchObject({
    warehouseCode: "MAIN",
    lines: [
      { itemCode: "PAPER", quantity: 40, missing: 0, batches: null },
      { itemCode: "MILK", quantity: 15, missing: 0, batches: null },
    ],
  });
  unmount();
  permissions = [];
  show(<ArrivalScreen />);
  expect(await screen.findByText("Printing paper")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Save arrival" })).toBeNull();
});

it("shows an arrival with what is missing and leads to its transfer; it is not corrected", async () => {
  const user = userEvent.setup();
  permissions = ["inv.receipts.edit", "inv.documents.approve"];
  params = { id: "a1" };
  const [line] = document.lines;
  answers({
    ...lists,
    "GET /api/v1/inv/stock-documents/a1": {
      ...document,
      id: "a1",
      number: "SA-000001",
      kind: "Arrival",
      transferId: "t1",
      lines: [{ ...line, quantity: 30, missing: 2 }],
    },
  });
  show(<StockDocumentScreen />);
  expect(await screen.findByRole("columnheader", { name: /Missing/ })).toBeVisible();
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Goods on the way" }));
  expect(open).toHaveBeenCalledWith("/inv/on-the-way/t1");
});
