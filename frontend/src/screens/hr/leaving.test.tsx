// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Leaving } from "@/lib/api/hr/leaving";
import type { Payslip } from "@/lib/api/hr/payroll";
import { fakeBackend, show } from "@/test/harness";
import LeavingScreen from "./leaving";
import LeavingListScreen from "./leaving-list";
import { NoticeDialog } from "./leaving-parts";
import { payDaysText } from "./payslips";
import TimeSetupScreen from "./time-setup";
import { missingKinds } from "./usual-leave";

const open = vi.fn();
const setTitle = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "d1" }, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
const root = "/api/v1/hr/leaving";
const item = {
  id: "i1",
  area: "ICT",
  name: "Laptop",
  state: "Open" as const,
  amount: 0,
  note: null,
  decidedBy: null,
  decidedAt: null,
};
const leaving: Leaving = {
  id: "d1",
  number: "LEA-000001",
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  reason: "Resigned",
  noticeOn: "2026-10-01",
  lastDay: "2026-10-31",
  holdFrom: "2026-10-01",
  note: null,
  state: "Clearing",
  items: [item],
  chargesTotal: 0,
  recovered: 0,
  owed: 0,
  toPay: [],
  finalRuns: [],
  createdBy: "ann",
  clearedAt: null,
  clearedBy: null,
  withdrawnAt: null,
  withdrawnBy: null,
  withdrawReason: null,
};
const setup = { holdPay: true, checks: [{ area: "ICT", name: "Laptop" }] };

beforeEach(() => {
  permissions = ["hr.leaving.view", "hr.leaving.manage", "hr.leaving.clear", "hr.payroll.run"];
  open.mockReset();
  answers({
    [`GET ${root}/d1`]: leaving,
    [`GET ${root}/setup`]: setup,
    [`PUT ${root}/setup`]: setup,
    [`GET ${root}`]: [],
    [`PUT ${root}/d1/items/i1`]: leaving,
    [`POST ${root}`]: leaving,
    [`POST ${root}/d1/final-pay`]: leaving,
    "GET /api/v1/hr/employees": [],
    "GET /api/v1/hr/leave/types": [],
    "GET /api/v1/hr/work-week": { days: [], holidays: [] },
    "POST /api/v1/hr/leave/types": {},
  });
});

it("clears only once everything is returned or charged", async () => {
  const user = userEvent.setup();
  show(<LeavingScreen />);
  expect(await screen.findByRole("button", { name: "Clear" })).toHaveProperty("disabled", true);
  await user.click((await screen.findAllByText("Laptop"))[0] as HTMLElement);
  const dialog = await screen.findByRole("dialog");
  await user.selectOptions(within(dialog).getByRole("combobox"), "Charged");
  await user.type(within(dialog).getByLabelText(/To deduct/), "45000");
  await user.click(within(dialog).getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${root}/d1/items/i1`)).toEqual({ state: "Charged", amount: 45000, note: null }),
  );
});

it("offers the final pay for the months that waited, and says what is still owed", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${root}/d1`]: { ...leaving, state: "Cleared", toPay: ["2026-10-01"], owed: 1500 },
    [`POST ${root}/d1/final-pay`]: leaving,
  });
  show(<LeavingScreen />);
  expect(await screen.findByText(/1,500\.00 for things not returned is still owed/)).toBeTruthy();
  expect(screen.queryByRole("button", { name: "Clear" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Final pay" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Final pay" }));
  await waitFor(() => expect(sent(`POST ${root}/d1/final-pay`)).toHaveProperty("payDate"));
});

it("starts a notice with what the settings say about pay, from the month of the notice", async () => {
  const user = userEvent.setup();
  show(<NoticeDialog employeeCode="E1" onClose={() => {}} />);
  await waitFor(() =>
    expect(screen.getByLabelText("Pay waits until they are cleared").getAttribute("aria-checked")).toBe(
      "true",
    ),
  );
  const [given, last] = [screen.getByLabelText(/Notice given on/), screen.getByLabelText(/Last day/)];
  await user.clear(given);
  await user.type(given, "2026-11-10");
  await user.type(last, "2026-12-10");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`POST ${root}`)).toMatchObject({
      lastDay: "2026-12-10",
      holdFrom: "2026-11-01",
      reason: "Resigned",
    }),
  );
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/leaving/d1"));
});

it("keeps the list of what to clear, for those who manage it", async () => {
  const user = userEvent.setup();
  show(<LeavingListScreen />);
  await user.click(await screen.findByRole("tab", { name: "What to clear" }));
  await user.click(await screen.findByRole("button", { name: "Add to the list" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^What/), "Uniform");
  await user.type(within(dialog).getByLabelText(/Who checks it/), "Stores");
  await user.click(within(dialog).getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${root}/setup`)).toEqual({
      checks: [...setup.checks, { area: "Stores", name: "Uniform" }],
    }),
  );
});

it("says why the basic salary is less", () => {
  const slip = { fullBasic: null } as Payslip;
  expect(payDaysText(slip)).toBeNull();
  expect(
    payDaysText({
      ...slip,
      fullBasic: 21000,
      workingDays: 21,
      notEmployedDays: 0,
      unpaidLeaveDays: 0.5,
      absentDays: 1,
      suspendedDays: 0,
    }),
  ).toBe("19.5 of 21 working days (0.5 unpaid leave, 1 absent). Basic salary for a whole month: 21,000.00.");
});

it("adds only the usual kinds of leave this client gives, with their own days", async () => {
  expect(missingKinds([{ code: "AL", name: "Annual Leave" }]).map((k) => k.code)).not.toContain("ANNUAL");
  permissions = ["hr.leave.manage"];
  const user = userEvent.setup();
  show(<TimeSetupScreen />);
  await user.click(await screen.findByRole("tab", { name: "Kinds of leave" }));
  await user.click(await screen.findByRole("button", { name: "Add usual kinds" }));
  const dialog = await screen.findByRole("dialog");
  await user.click(within(dialog).getByLabelText("Annual leave"));
  const days = within(dialog).getByLabelText("Annual leave: days per year");
  await user.clear(days);
  await user.type(days, "24");
  await user.click(within(dialog).getByRole("button", { name: "Add" }));
  await waitFor(() =>
    expect(sent("POST /api/v1/hr/leave/types")).toMatchObject({
      code: "ANNUAL",
      daysPerYear: 24,
      isPaid: true,
    }),
  );
  expect(calls().filter((c) => c === "POST /api/v1/hr/leave/types")).toHaveLength(1);
});
