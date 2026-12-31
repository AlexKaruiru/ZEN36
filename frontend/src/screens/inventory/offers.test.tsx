// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, expect, it, vi } from "vitest";
import type { Offer } from "@/lib/api/inventory/stock";
import { fakeBackend, pick, show } from "@/test/harness";
import OfferScreen from "./offer";
import NewOfferScreen, { CorrectOfferScreen } from "./offer-new";
import { offerHours, offerSays } from "./offer-parts";
import OffersScreen from "./offers";

const open = vi.fn();
const close = vi.fn();
let permissions: string[] = [];
let userName = "ann";
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName }),
  useScreenTab: () => ({ params: { id: "o1" }, setTitle: () => {}, setUnsaved: () => {}, close }),
  useCan: (p: string) => permissions.includes(p),
}));
const { answers, sent } = fakeBackend();

const everyDay: Offer["days"] = [
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
];
const offer: Offer = {
  id: "o1",
  code: "OFF-000001",
  name: "Three snacks for 100",
  kind: "SetPrice",
  value: 100,
  quantity: 3,
  freeQuantity: null,
  firstDay: "2027-01-01",
  lastDay: "2027-01-07",
  days: everyDay,
  from: "17:00:00",
  to: null,
  items: ["BREAD"],
  groups: ["SNACKS"],
  state: "Waiting",
  stoppedAt: null,
  stoppedBy: null,
  status: "Pending",
  changedBy: "ann",
  changedAt: "2026-12-31T08:00:00Z",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
};
const lists = {
  "GET /api/v1/inv/items": [
    { id: "i1", code: "BREAD", name: "Bread 400g", isActive: true },
    { id: "i2", code: "MILK", name: "Milk 500ml", isActive: true },
  ],
  "GET /api/v1/inv/item-groups": [{ id: "g1", code: "SNACKS", name: "Snacks", isActive: true }],
};
const one = "GET /api/v1/inv/offers/o1";

beforeEach(() => {
  permissions = ["inv.stock.view", "inv.setup.edit"];
  userName = "ann";
  open.mockClear();
  close.mockClear();
});

it("says what an offer gives in a few words", () => {
  const says = (kind: Offer["kind"], value: number, quantity: number | null, freeQuantity: number | null) =>
    offerSays({ kind, value, quantity, freeQuantity });
  expect(says("PercentOff", 12.5, null, null)).toBe("12.5% off");
  expect(says("AmountOff", 20, 6, null)).toBe("20.00 off each, from 6");
  expect(says("SetPrice", 100, 3, null)).toBe("3 for 100.00");
  expect(says("BuyGet", 100, 2, 1)).toBe("Buy 2, get 1 free");
  expect(says("BuyGet", 50, 1, 1)).toBe("Buy 1, get 1 at 50% off");
  expect(offerHours({ from: "17:00:00", to: "19:00:00" })).toBe("17:00 – 19:00");
  expect(offerHours({ from: null, to: null })).toBe("");
});

it("lists offers with what they are for, by name", async () => {
  answers({
    ...lists,
    "GET /api/v1/inv/offers": [offer, { ...offer, id: "o2", items: [], groups: [], state: "Running" }],
  });
  show(<OffersScreen />);
  const [first, second] = (await screen.findAllByText("Three snacks for 100")).map((e) => e.closest("tr"));
  await waitFor(() => expect(first).toHaveTextContent("Snacks, Bread 400g"));
  expect(first).toHaveTextContent("Waiting for approval");
  expect(second).toHaveTextContent("Everything");
});

it("makes a buy-two-get-one offer for a group and an item, on some days", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/inv/offers": offer });
  show(<NewOfferScreen />);
  const save = screen.getByRole("button", { name: "Save offer" });
  expect(save).toBeDisabled();
  await user.type(screen.getByLabelText(/^Name/), "Buy two, get one");
  await user.selectOptions(screen.getByLabelText(/^Kind of offer/), "BuyGet");
  await user.type(screen.getByLabelText(/^Buy/), "2");
  expect(screen.getByText("Buy 2, get 1 free")).toBeInTheDocument();
  await pick(user, screen.getByRole("combobox", { name: "Add a group" }), "Snacks");
  await pick(user, screen.getByRole("combobox", { name: "Add an item" }), "Milk");
  await pick(user, screen.getByRole("combobox", { name: "Add an item" }), "Bread");
  await user.click(screen.getByRole("button", { name: "Remove Bread 400g" }));
  fireEvent.change(screen.getByLabelText(/^First day/), { target: { value: "2027-01-01" } });
  fireEvent.change(screen.getByLabelText(/^Last day/), { target: { value: "2027-01-31" } });
  fireEvent.change(screen.getByLabelText(/^From/), { target: { value: "17:00" } });
  for (const day of everyDay.slice(1, 6)) await user.click(screen.getByLabelText(day));
  await user.click(save);
  await waitFor(() => expect(open).toHaveBeenCalledWith("/inv/offers/o1"));
  expect(sent("POST /api/v1/inv/offers")).toEqual({
    name: "Buy two, get one",
    kind: "BuyGet",
    value: 100,
    quantity: 2,
    freeQuantity: 1,
    firstDay: "2027-01-01",
    lastDay: "2027-01-31",
    days: ["Saturday", "Sunday"],
    from: "17:00:00",
    to: null,
    items: ["MILK"],
    groups: ["SNACKS"],
  });
});

it("corrects an offer from what it says now", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [one]: { ...offer, state: "Running", status: "Approved" },
    "PUT /api/v1/inv/offers/o1": offer,
  });
  show(<CorrectOfferScreen />);
  await screen.findByText(/the till does not take it off/);
  const price = screen.getByLabelText(/^Price together/);
  await user.clear(price);
  await user.type(price, "110");
  await user.click(screen.getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(close).toHaveBeenCalled());
  expect(sent("PUT /api/v1/inv/offers/o1")).toMatchObject({
    value: 110,
    quantity: 3,
    from: "17:00:00",
    items: ["BREAD"],
    groups: ["SNACKS"],
  });
});

it("is approved by someone else, and stopped by whoever may set up", async () => {
  const user = userEvent.setup();
  let now: Offer = offer;
  answers({
    ...lists,
    [one]: () => now,
    "POST /api/v1/inv/offers/o1/approve": () => {
      now = { ...offer, status: "Approved", state: "Running", verifiedBy: "bob" };
      return now;
    },
    "POST /api/v1/inv/offers/o1/stop": () => {
      now = { ...now, state: "Stopped", stoppedBy: "bob", stoppedAt: "2027-01-02T08:00:00Z" };
      return now;
    },
  });
  permissions.push("inv.documents.approve");
  userName = "bob";
  show(<OfferScreen />);
  expect(await screen.findByText("From 17:00")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Stop offer" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Approve" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Approve" }));
  await screen.findByText("Running");
  expect(sent("POST /api/v1/inv/offers/o1/approve")).toEqual({ remarks: null, changedAt: offer.changedAt });

  await user.click(screen.getByRole("button", { name: "Stop offer" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Stop offer" }));
  await screen.findByText("Stopped");
  expect(screen.queryByRole("button", { name: "Correct" })).toBeNull();
});
