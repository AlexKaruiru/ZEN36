// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { AccessRequest, Choices, CoreUser, GlBatch } from "@/lib/api/banking/banking";
import { fakeBackend, pick, show } from "@/test/harness";
import AccessScreen from "./access";
import GlScreen from "./gl";
import GlDayScreen from "./gl-day";
import MapsScreen from "./maps";
import PersonScreen from "./person";
import RequestScreen from "./request";
import RequestsScreen from "./requests";

const open = vi.fn();
const closeTab = vi.fn();
let permissions: string[] = [];
let id = "";
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id }, setTitle: () => {}, setUnsaved: () => {}, close: closeTab }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
/** Each row is there twice: in the table, and as a card for phones. */
const inTable = async (name: string) => within(await screen.findByRole("table", { name }));

const bnk = "/api/v1/bnk";
const choices: Choices = {
  systemName: "T24",
  linkOn: true,
  defaultCoreBranch: "001",
  staff: [
    { code: "E1", name: "Achieng Otieno", department: "Finance", jobTitle: "Accountant", isActive: true },
    { code: "E2", name: "Brian Mwangi", department: "Stores", jobTitle: "Gardener", isActive: true },
    { code: "E3", name: "Cynthia Wanjiru", department: "Shop", jobTitle: "Cashier", isActive: false },
  ],
  branches: [{ code: "NRB", name: "Nairobi" }],
  accounts: [
    { code: "1020", name: "Cash on hand", type: "Asset" },
    { code: "4000", name: "Sales", type: "Income" },
  ],
};
const teller: CoreUser = {
  staffCode: "E3",
  name: "Cynthia Wanjiru",
  coreUserId: "CWANJIRU",
  coreBranchCode: "001",
  roles: ["TELLER", "ENQUIRY"],
  status: "Active",
  disabledAt: null,
};
const change: AccessRequest = {
  number: "AR-1",
  kind: "Change",
  reason: "Mover",
  staffCode: "E3",
  name: "Cynthia Wanjiru",
  coreBranchCode: "002",
  roles: ["TELLER", "SUPERVISOR"],
  note: null,
  status: "PendingApproval",
  requestedBy: "bob",
  approvedBy: null,
  attempts: 0,
  lastError: null,
  coreUserId: null,
  createdAt: "2026-12-20T08:00:00Z",
  completedAt: null,
};
const day: GlBatch = {
  businessDate: "2026-12-21",
  status: "Imported",
  debit: 500,
  credit: 500,
  journalNumber: null,
  journalId: null,
  postedBy: null,
  lines: [
    { coreAccount: "10001", name: "Vault cash", debit: 500, credit: 0, accountCode: "1020" },
    { coreAccount: "40001", name: "Fees", debit: 0, credit: 500, accountCode: null },
  ],
};
const lists = {
  [`GET ${bnk}/choices`]: choices,
  [`GET ${bnk}/access/users`]: [teller],
  [`GET ${bnk}/access/requests`]: [change],
};
const all = ["setup.manage", "access.view", "access.request", "access.approve", "gl.import", "gl.post"];
beforeEach(() => {
  open.mockReset();
  closeTab.mockReset();
  permissions = all.map((p) => `bnk.${p}`);
});

it("compares with HR and says what was asked for and who was left out", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [`POST ${bnk}/access/sync`]: {
      asOf: "2026-12-24",
      raised: [change],
      skipped: [{ staffCode: "E2", name: "Brian Mwangi", reason: "No roles for job 'Gardener'." }],
      unknownStaff: ["X99"],
    },
  });
  show(<AccessScreen />);
  await user.click(await screen.findByRole("button", { name: "Compare with HR" }));
  await user.click(screen.getByRole("button", { name: "Compare" }));
  const result = within(await screen.findByRole("dialog", { name: "Requests made: 1" }));
  expect(result.getByText(/TELLER, SUPERVISOR/)).toBeVisible();
  expect(result.getByText(/No roles for job/)).toBeVisible();
  expect(result.getByText("X99")).toBeVisible();
});

it("asks for a new user, only for people who have none and still work here", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${bnk}/access/requests`]: { ...change, number: "AR-2" } });
  show(<AccessScreen />);
  await inTable("Core banking access");
  await user.click(screen.getByRole("button", { name: "Ask for access" }));
  await user.click(screen.getByRole("combobox", { name: /Staff member/ }));
  expect(screen.getAllByRole("option").map((o) => o.textContent)).toEqual([
    "Achieng OtienoE1",
    "Brian MwangiE2",
  ]);
  await user.keyboard("achieng{Enter}");
  await user.type(screen.getByLabelText(/Roles in core/), "gl-view, reports");
  await user.click(screen.getByRole("button", { name: "Send for approval" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/banking/approvals/AR-2"));
  expect(sent(`POST ${bnk}/access/requests`)).toEqual({
    staffCode: "E1",
    kind: "Create",
    coreBranchCode: null,
    roles: ["GL-VIEW", "REPORTS"],
    note: null,
  });
});

it("warns when someone who left can still work in core banking, and switches them off", async () => {
  const user = userEvent.setup();
  id = "E3";
  answers({
    ...lists,
    [`GET ${bnk}/access/requests`]: [{ ...change, status: "Done" }],
    [`POST ${bnk}/access/requests`]: { ...change, kind: "Disable" },
  });
  show(<PersonScreen />);
  expect(await screen.findByText(/has left but can still work/)).toBeVisible();
  await user.click(await screen.findByRole("button", { name: "Switch off" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Switch off" }));
  await waitFor(() =>
    expect(sent(`POST ${bnk}/access/requests`)).toMatchObject({ kind: "Disable", roles: null }),
  );
});

it("offers no second request while one is open", async () => {
  id = "E3";
  answers(lists);
  show(<PersonScreen />);
  expect(await screen.findByRole("link", { name: "AR-1" })).toHaveAttribute(
    "href",
    "/banking/approvals/AR-1",
  );
  expect(screen.queryByRole("button", { name: "Change access" })).toBeNull();
});

it("shows the approver what changes, and asks for no remarks nobody keeps", async () => {
  const user = userEvent.setup();
  id = "AR-1";
  answers({ ...lists, [`POST ${bnk}/access/requests/AR-1/approve`]: { ...change, status: "Approved" } });
  show(<RequestScreen />);
  expect(await screen.findByText("001, asked: 002")).toBeVisible();
  expect(screen.getByText("ENQUIRY").tagName).toBe("S"); // taken away
  await user.click(screen.getByRole("button", { name: "Approve" }));
  expect(screen.queryByLabelText("Remarks")).toBeNull();
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(calls()).toContain(`POST ${bnk}/access/requests/AR-1/approve`));
});

it("sends a failed switch-off again, which cannot be rejected", async () => {
  const user = userEvent.setup();
  id = "AR-1";
  const failed = { ...change, kind: "Disable", status: "Failed", lastError: "No answer.", attempts: 5 };
  answers({
    ...lists,
    [`GET ${bnk}/access/requests`]: [failed],
    [`POST ${bnk}/access/requests/AR-1/retry`]: failed,
    [`POST ${bnk}/access/process`]: { done: 1, failed: 0, requests: [] },
  });
  show(<RequestScreen />);
  expect(await screen.findByText("No answer.")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Reject" })).toBeNull();
  await user.click(await screen.findByRole("button", { name: "Send again" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Send again" }));
  await waitFor(() => expect(calls().at(-1)).toMatch(/^GET/));
  expect(calls().filter((c) => c.startsWith("POST"))).toEqual([
    `POST ${bnk}/access/requests/AR-1/retry`,
    `POST ${bnk}/access/process`,
  ]);
});

it("counts what is ready to send, and says when the link is off", async () => {
  answers({
    ...lists,
    [`GET ${bnk}/access/requests`]: [{ ...change, status: "Approved" }],
  });
  show(<RequestsScreen />);
  expect(await screen.findByRole("button", { name: "Send 1 approved" })).toBeVisible();
  answers({ ...lists, [`GET ${bnk}/choices`]: { ...choices, linkOn: false } });
  show(<RequestsScreen />);
  expect(await screen.findByText(/The link to T24 is off/)).toBeVisible();
});

it("imports a day only when it balances", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`GET ${bnk}/gl`]: [], [`POST ${bnk}/gl`]: day });
  show(<GlScreen />);
  await user.click(await screen.findByRole("button", { name: "Import totals" }));
  const dialog = within(screen.getByRole("dialog"));
  const cells = dialog.getByLabelText(/paste/i);
  const save = dialog.getByRole("button", { name: "Import" });
  fireEvent.change(cells, { target: { value: "account,debit,credit\n10001,500,0\n40001,0,400" } });
  expect(dialog.getByText("Debits and credits differ by 100.00.")).toBeVisible();
  expect(save).toBeDisabled();
  fireEvent.change(cells, { target: { value: "account,debit,credit\n10001,500,0\n40001,0,500" } });
  fireEvent.change(dialog.getByLabelText(/Business day/), { target: { value: "2026-12-21" } });
  await user.click(save);
  await waitFor(() => expect(open).toHaveBeenCalledWith("/banking/gl/2026-12-21"));
  expect(sent(`POST ${bnk}/gl`)).toEqual({
    businessDate: "2026-12-21",
    lines: [
      { coreAccount: "10001", name: null, debit: 500, credit: 0 },
      { coreAccount: "40001", name: null, debit: 0, credit: 500 },
    ],
  });
});

it("asks for the missing ledger account before a day can be posted", async () => {
  const user = userEvent.setup();
  id = "2026-12-21";
  let mapped = false;
  answers({
    ...lists,
    [`GET ${bnk}/gl/2026-12-21`]: () =>
      mapped
        ? { ...day, lines: day.lines.map((l) => ({ ...l, accountCode: l.accountCode ?? "4000" })) }
        : day,
    [`PUT ${bnk}/maps/gl`]: () => {
      mapped = true;
      return {};
    },
    [`POST ${bnk}/gl/2026-12-21/post`]: { ...day, status: "Posted", journalNumber: 7 },
  });
  show(<GlDayScreen />);
  await user.click(await screen.findByRole("button", { name: "Choose ledger accounts" }));
  expect(screen.queryByRole("button", { name: "Post to ledger", hidden: true })).toBeNull();
  await pick(user, screen.getByRole("combobox", { name: "40001 Fees" }), "sales");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await user.click(await screen.findByRole("button", { name: "Post to ledger" }));
  expect(sent(`PUT ${bnk}/maps/gl`)).toEqual({ coreAccount: "40001", accountCode: "4000" });
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Post to ledger" }));
  await waitFor(() => expect(calls()).toContain(`POST ${bnk}/gl/2026-12-21/post`));
});

it("removes a wrong day and closes its tab", async () => {
  const user = userEvent.setup();
  id = "2026-12-21";
  answers({ ...lists, [`GET ${bnk}/gl/2026-12-21`]: day, [`DELETE ${bnk}/gl/2026-12-21`]: null });
  show(<GlDayScreen />);
  await user.click(await screen.findByRole("button", { name: "Remove" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/banking/gl"));
  expect(closeTab).toHaveBeenCalled();
});

it("links a posted day to its journal for those who see the ledger, and leaves it alone", async () => {
  id = "2026-12-21";
  permissions = ["bnk.gl.import", "bnk.gl.post", "fin.accounts.view"];
  answers({
    ...lists,
    [`GET ${bnk}/gl/2026-12-21`]: { ...day, status: "Posted", journalNumber: 7, journalId: "j7" },
  });
  show(<GlDayScreen />);
  expect(await screen.findByRole("link")).toHaveAttribute("href", "/ledger/journals/j7");
  expect(screen.queryByRole("button", { name: "Remove" })).toBeNull();
});

it("maps jobs to roles, names the jobs without any, and removes a map", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    [`GET ${bnk}/maps/roles`]: [{ id: "m1", jobTitle: "ACCOUNTANT", department: null, roles: ["GL-VIEW"] }],
    [`PUT ${bnk}/maps/roles`]: {},
    [`DELETE ${bnk}/maps/roles/m1`]: null,
  });
  show(<MapsScreen />);
  expect(await screen.findByText("Gardener")).toBeVisible(); // the cashier has left, the accountant has roles
  await user.click(screen.getByRole("button", { name: "Add" }));
  await user.type(screen.getByLabelText(/Job title/), "Gardener");
  await user.type(screen.getByLabelText(/Roles in core/), "enquiry");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${bnk}/maps/roles`)).toEqual({
      jobTitle: "Gardener",
      department: null,
      roles: ["ENQUIRY"],
    }),
  );
  const table = await inTable("Roles by job");
  await user.click(table.getByRole("button", { name: "Remove ACCOUNTANT?" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(calls()).toContain(`DELETE ${bnk}/maps/roles/m1`));
});
