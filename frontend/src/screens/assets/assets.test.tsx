// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { type ReactNode, useState } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { MonthInput } from "@/components/ui";
import type { Asset, AssetCategory, DepreciationRun, Disposal } from "@/lib/api/fa/assets";
import { today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import AdjustmentsScreen from "./adjustments";
import AssetScreen from "./asset";
import NewAssetScreen from "./asset-new";
import AssetsScreen from "./assets";
import AssetCategoriesScreen from "./categories";
import { firstAdjustmentDate } from "./change-dialogs";
import NewDepreciationRunScreen from "./depreciation-new";
import DepreciationRunScreen from "./depreciation-run";
import DisposalsScreen from "./disposals";

const open = vi.fn();
const setUnsaved = vi.fn();
const setTitle = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "a1" }, setTitle, setUnsaved }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const decided = { verifiedBy: "bob", verifiedAt: "2026-12-01T08:00:00Z", verifierRemarks: null };
const van: Asset = {
  id: "a1",
  number: "FA-000001",
  name: "Delivery van",
  description: null,
  location: "Nairobi",
  serialNumber: "KDA 123A",
  categoryCode: "VEH",
  acquisitionDate: "2026-11-20",
  cost: 1200000,
  residualValue: 0,
  fundingAccountCode: "2100",
  method: "StraightLine",
  usefulLifeMonths: 60,
  annualRatePercent: null,
  depreciationStartMonth: "2026-12-01",
  accumulatedDepreciation: 20000,
  netBookValue: 1180000,
  depreciatedToMonth: "2026-12-01",
  disposedOn: null,
  status: "Approved",
  journalId: "j1",
  postingError: null,
  changedBy: "ann",
  ...decided,
};
const laptop: Asset = {
  ...van,
  id: "a2",
  number: "FA-000002",
  name: "Laptop",
  categoryCode: "PC",
  cost: 90000,
  accumulatedDepreciation: 0,
  netBookValue: 90000,
  depreciatedToMonth: null,
  status: "Pending",
  journalId: null,
};
const oldDesk: Asset = { ...van, id: "a3", number: "FA-000003", name: "Old desk", disposedOn: "2026-12-05" };
const vehicles: AssetCategory = {
  id: "c1",
  code: "VEH",
  name: "Vehicles",
  method: "StraightLine",
  usefulLifeMonths: 60,
  annualRatePercent: null,
  assetAccountCode: "1500",
  accumulatedDepreciationAccountCode: "1590",
  depreciationExpenseAccountCode: "6500",
  disposalAccountCode: "6590",
  isActive: true,
};
const run: DepreciationRun = {
  id: "a1",
  number: "DEP-2026-12",
  month: "2026-12-01",
  total: 20000,
  status: "Pending",
  journalId: null,
  postingError: null,
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  changedBy: "bob",
  lines: [
    {
      assetId: "a1",
      assetNumber: "FA-000001",
      expenseAccountCode: "6500",
      accumulatedAccountCode: "1590",
      amount: 20000,
    },
  ],
};
const disposal: Disposal = {
  id: "d1",
  number: "DSP-000001",
  assetId: "a1",
  assetNumber: "FA-000001",
  disposalDate: "2026-12-31",
  proceeds: 1100000,
  proceedsAccountCode: "1010",
  reason: "Sold",
  gainOrLoss: null,
  status: "Pending",
  journalId: null,
  postingError: null,
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  changedBy: "ann",
};
const fa = "/api/v1/fa";
const lists = {
  [`GET ${fa}/assets`]: [van, laptop, oldDesk],
  [`GET ${fa}/assets/a1`]: van,
  [`GET ${fa}/assets/a1/schedule`]: [
    { month: "2027-01-01", charge: 20000, accumulated: 40000, netBookValue: 1160000 },
  ],
  [`GET ${fa}/assets/a1/transfers`]: [],
  [`GET ${fa}/categories`]: [
    vehicles,
    { ...vehicles, id: "c2", code: "PC", name: "Computers", isActive: false },
  ],
  [`GET ${fa}/accounts`]: [
    { code: "1010", name: "Bank", type: "Asset" },
    { code: "1500", name: "Equipment", type: "Asset" },
    { code: "1590", name: "Accumulated depreciation", type: "Asset" },
    { code: "2100", name: "Payables", type: "Liability" },
    { code: "3100", name: "Reserve", type: "Equity" },
    { code: "6500", name: "Depreciation", type: "Expense" },
    { code: "6590", name: "Disposal result", type: "Expense" },
  ],
  [`GET ${fa}/adjustments`]: [],
  [`GET ${fa}/disposals`]: [],
  [`GET ${fa}/depreciation-runs`]: [],
};
const field = (name: RegExp) => screen.getByRole("textbox", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });
const button = (name: string | RegExp) => screen.getByRole("button", { name });

beforeEach(() => {
  open.mockReset();
  permissions = [
    "fa.assets.edit",
    "fa.assets.transfer",
    "fa.adjustments.edit",
    "fa.disposals.edit",
    "fa.categories.edit",
  ];
});

it("lists what is in the register, with totals of what is in use only", async () => {
  const user = userEvent.setup();
  answers(lists);
  show(<AssetsScreen />);
  expect(await screen.findByRole("button", { name: "Delivery van" })).toBeVisible();
  expect(button("Laptop")).toBeVisible();
  expect(screen.queryByText("Old desk")).toBeNull();
  const totals = screen.getByText("Assets in use").closest("dl") as HTMLElement;
  expect(within(totals).getByText("1,180,000.00")).toBeVisible(); // not the laptop, which waits for approval
  await user.selectOptions(combo(/^Show/), "Disposed");
  expect(button("Old desk")).toBeVisible();
  expect(screen.queryByText("Laptop")).toBeNull();
});

it("adds an asset taken over from an old register", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${fa}/assets`]: laptop });
  show(<NewAssetScreen />);
  await user.click(await screen.findByRole("combobox", { name: /^Category/ }));
  await waitFor(() => expect(screen.getByRole("option", { name: /Vehicles/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Computers/ })).toBeNull(); // switched off
  await user.keyboard("vehicles{Enter}");
  expect(screen.getByText("Equal amounts over 60 months")).toBeVisible();
  await user.type(field(/^Name/), "Lorry");
  await user.type(field(/^Cost/), "1,200,000");
  fireEvent.change(screen.getByLabelText(/^Bought on/), { target: { value: "2024-01-10" } });
  await user.click(combo(/^Paid from/));
  await waitFor(() => expect(screen.getByRole("option", { name: /Reserve/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /6500/ })).toBeNull();
  await user.keyboard("3100{Enter}");
  await user.click(screen.getByRole("switch", { name: /already had it/ }));
  expect(button("Save asset")).toBeDisabled(); // up to which month?
  await user.type(field(/^Depreciated before/), "700000");
  const upTo = combo(/^Up to and including/);
  await user.selectOptions(upTo, "November");
  await user.type(within(upTo.closest(".flex") as HTMLElement).getByRole("textbox"), "2026");
  await user.click(button("Save asset"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/fa/assets/a2"));
  expect(sent(`POST ${fa}/assets`)).toEqual({
    categoryCode: "VEH",
    name: "Lorry",
    description: null,
    location: null,
    serialNumber: null,
    terms: {
      acquisitionDate: "2024-01-10",
      cost: 1200000,
      residualValue: 0,
      fundingAccountCode: "3100",
      depreciationStartMonth: null,
      openingAccumulatedDepreciation: 700000,
      depreciatedToMonth: "2026-11-01",
    },
  });
});

it("writes an asset down, against an expense only", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${fa}/adjustments`]: { ...disposal, id: "j9", kind: "Impairment" } });
  show(<AssetScreen />);
  await user.click(await screen.findByRole("button", { name: "Change" }));
  await user.click(await screen.findByRole("menuitem", { name: "Write down" }));
  await user.type(field(/^Amount/), "80000");
  expect(screen.getByText("Book value now: 1,180,000.00.")).toBeVisible();
  await user.click(combo(/^Charge it to/));
  await waitFor(() => expect(screen.getByRole("option", { name: /6590/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Bank/ })).toBeNull();
  await user.keyboard("6590{Enter}");
  await user.type(field(/^Reason/), "Accident");
  await user.click(button("Save change"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/fa/adjustments/j9"));
  expect(sent(`POST ${fa}/adjustments`)).toMatchObject({
    assetId: "a1",
    kind: "Impairment",
    amount: 80000,
    contraAccountCode: "6590",
    reason: "Accident",
  });
});

it("says what is lost or gained on a sale, and asks where the money went only when there is some", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${fa}/disposals`]: disposal });
  show(<DisposalsScreen />);
  await user.click(await screen.findByRole("button", { name: "Dispose of an asset" }));
  await user.click(combo(/^Asset/));
  await waitFor(() => expect(screen.getByRole("option", { name: /Delivery van/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Laptop|Old desk/ })).toBeNull(); // not in use
  await user.keyboard("van{Enter}");
  expect(screen.getByText(/A loss of 1,180,000.00/)).toBeVisible();
  expect(screen.queryByRole("combobox", { name: /Received into/ })).toBeNull();
  await user.type(field(/^Received for it/), "1,200,000");
  expect(screen.getByText(/A gain of 20,000.00/)).toBeVisible();
  expect(button("Save disposal")).toBeDisabled();
  await pick(user, combo(/^Received into/), "bank");
  await user.type(field(/^Reason/), "Sold");
  await user.click(button("Save disposal"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/fa/disposals/d1"));
  expect(sent(`POST ${fa}/disposals`)).toMatchObject({ proceeds: 1200000, proceedsAccountCode: "1010" });
});

it("offers corrections only until an asset is posted, and moving keeps the location out of the details", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`PUT ${fa}/assets/a1/details`]: van, [`POST ${fa}/assets/a1/transfers`]: van });
  show(<AssetScreen />);
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  expect(screen.queryByRole("button", { name: "Correct cost and dates" })).toBeNull();
  await user.type(field(/^Name/), " 2");
  await user.click(button("Save changes"));
  await waitFor(() => expect(calls()).toContain(`PUT ${fa}/assets/a1/details`));
  expect(sent(`PUT ${fa}/assets/a1/details`)).toMatchObject({ name: "Delivery van 2", location: "Nairobi" });
  await user.click(button("Change"));
  await user.click(await screen.findByRole("menuitem", { name: "Move" }));
  expect(screen.getByText("It is at Nairobi now.")).toBeVisible();
  await user.type(field(/^New location/), "Mombasa");
  await user.click(button("Move"));
  await waitFor(() =>
    expect(sent(`POST ${fa}/assets/a1/transfers`)).toMatchObject({ toLocation: "Mombasa" }),
  );
});

it("corrects an asset that waits for approval, starting from what it has", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [`GET ${fa}/assets/a1`]: { ...laptop, id: "a1" },
    [`PUT ${fa}/assets/a1/terms`]: laptop,
  });
  show(<AssetScreen />);
  expect(await screen.findByText(/You entered or corrected this/)).toBeVisible();
  await user.click(button("Correct cost and dates"));
  await user.clear(field(/^Cost/));
  await user.type(field(/^Cost/), "95000");
  await user.click(button("Save correction"));
  await waitFor(() => expect(calls()).toContain(`PUT ${fa}/assets/a1/terms`));
  expect(sent(`PUT ${fa}/assets/a1/terms`)).toMatchObject({
    cost: 95000,
    fundingAccountCode: "2100",
    depreciationStartMonth: "2026-12-01",
    openingAccumulatedDepreciation: 0,
    depreciatedToMonth: null,
  });
});

const preview = `GET ${fa}/depreciation-runs/preview`;

it("runs the month the backend says is next", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [`GET ${fa}/depreciation-runs`]: [{ ...run, month: "2026-11-01", status: "Approved", journalId: "j2" }],
    [preview]: { ...run, id: null, status: null },
    [`POST ${fa}/depreciation-runs`]: run,
  });
  show(<NewDepreciationRunScreen />);
  await user.click(await screen.findByRole("button", { name: "Save Dec 2026 depreciation" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/fa/depreciation-runs/a1"));
  expect(calls()).toContain(preview); // no month asked
  expect(sent(`POST ${fa}/depreciation-runs`)).toEqual({ month: "2026-12-01" });
});

it("lets the first run start in any month, and says when nothing is due", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [preview]: (query: URLSearchParams) =>
      query.get("month") === "2025-03-01"
        ? { ...run, id: null, status: null, month: "2025-03-01" }
        : { status: 422, code: "fa.nothing_to_depreciate", detail: "x" },
  });
  show(<NewDepreciationRunScreen />);
  expect(await screen.findByText("No asset has depreciation due in that month.")).toBeVisible();
  await user.selectOptions(combo(/^Month/), "March");
  await user.clear(field(/^Year/));
  await user.type(field(/^Year/), "2025");
  expect(await screen.findByRole("button", { name: "Save Mar 2025 depreciation" })).toBeVisible();
});

it("asks to finish open changes before a run", async () => {
  answers({ ...lists, [`GET ${fa}/disposals`]: [disposal] });
  show(<NewDepreciationRunScreen />);
  expect(await screen.findByRole("link", { name: "DSP-000001" })).toHaveAttribute("href", "/fa/disposals/d1");
  expect(calls()).not.toContain(preview);
});

it("approves a run, and posts it again after the ledger refused", async () => {
  const user = userEvent.setup();
  permissions = ["fa.depreciation.approve"];
  const refused = { ...run, status: "Approved", postingError: "Period 2026-12 is closed." };
  let now: unknown = run;
  answers({
    ...lists,
    [`GET ${fa}/depreciation-runs/a1`]: () => now,
    [`POST ${fa}/depreciation-runs/a1/approve`]: () => {
      now = refused;
      return refused;
    },
    [`POST ${fa}/depreciation-runs/a1/post`]: () => {
      now = { ...refused, postingError: null, journalId: "j3" };
      return now;
    },
  });
  show(<DepreciationRunScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Approve" }));
  expect(await screen.findByText("Period 2026-12 is closed.")).toBeVisible();
  await user.click(button("Post again"));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Post again" }));
  expect(await screen.findByText("Posted")).toBeVisible();
});

it("adds a category by rate, and only then sends the rate", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${fa}/categories`]: vehicles });
  show(<AssetCategoriesScreen />);
  await user.click(await screen.findByRole("button", { name: "New category" }));
  await user.type(field(/^Name/), "Furniture");
  await user.type(field(/^Code/), "furn");
  await user.type(screen.getByRole("spinbutton", { name: /^Life in months/ }), "60");
  await user.selectOptions(combo(/^Depreciation \*?$|^Depreciation$/), "A percentage of what is left");
  await user.type(field(/^Percent a year/), "12.5");
  await pick(user, combo(/^Cost account/), "1500");
  await pick(user, combo(/^Accumulated/), "1590");
  await pick(user, combo(/^Depreciation expense/), "6500");
  await pick(user, combo(/^Gain or loss/), "6590");
  await user.click(button("Save category"));
  await waitFor(() => expect(calls()).toContain(`POST ${fa}/categories`));
  expect(sent(`POST ${fa}/categories`)).toEqual({
    code: "FURN",
    name: "Furniture",
    method: "ReducingBalance",
    usefulLifeMonths: null,
    annualRatePercent: 12.5,
    assetAccountCode: "1500",
    accumulatedDepreciationAccountCode: "1590",
    depreciationExpenseAccountCode: "6500",
    disposalAccountCode: "6590",
  });
});

it("offers nothing to change to someone who may only look", async () => {
  permissions = [];
  answers(lists);
  show(
    <>
      <AssetScreen />
      <AdjustmentsScreen />
      <AssetCategoriesScreen />
    </>,
  );
  expect(await screen.findByRole("heading", { name: /Delivery van/ })).toBeVisible();
  expect(await screen.findByText("No changes in value yet.")).toBeVisible();
  expect(await screen.findByText("Vehicles", { selector: "td *, td" })).toBeVisible();
  expect(screen.queryByRole("button", { name: /Edit|^Change|New category|Deactivate/ })).toBeNull();
});

function KeptMonth({ onChange }: { onChange: (month: string) => void }) {
  const [value, setValue] = useState("");
  return (
    <MonthInput
      value={value}
      onChange={(next) => {
        onChange(next);
        setValue(next);
      }}
    />
  );
}

it("gives a month only when it is complete", async () => {
  const user = userEvent.setup();
  const onChange = vi.fn();
  show(<KeptMonth onChange={onChange} />);
  await user.selectOptions(screen.getByRole("combobox"), "February");
  await user.type(screen.getByRole("textbox"), "2027");
  expect(onChange.mock.calls).toEqual([["2027-02-01"]]);
  await user.type(screen.getByRole("textbox"), "{Backspace}8");
  expect(onChange.mock.calls.slice(1)).toEqual([[""], ["2028-02-01"]]);
  expect(screen.getByRole("combobox")).toHaveDisplayValue("February"); // kept while the year is typed
});

it("dates a change in value after the months already charged", () => {
  const charged = (month: string | null) => ({ depreciatedToMonth: month }) as Asset;
  expect(firstAdjustmentDate(charged("2099-12-01"))).toBe("2100-01-01");
  expect(firstAdjustmentDate(charged("2020-01-01"))).toBe(today());
  expect(firstAdjustmentDate(charged(null))).toBe(today());
  expect(firstAdjustmentDate(undefined)).toBe(today());
});
