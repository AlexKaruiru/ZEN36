// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import AccountScreen from "./account";
import AccountsScreen from "./accounts";
import EntryScreen from "./entry";
import NewEntryScreen, { CorrectBankEntryScreen } from "./entry-new";
import ReconciliationScreen from "./reconciliation";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
const tab = { setTitle: () => {}, setUnsaved: () => {}, close: () => {} };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ ...tab, params }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  open.mockReset();
  permissions = ["fin.bank.edit"];
  params = {};
});

const kcb = {
  id: "b1",
  code: "KCB",
  name: "KCB current",
  bankName: "KCB",
  accountNumberLast4: "1234",
  currencyCode: "KES",
  glAccountCode: "1010",
  isActive: true,
};
const till = {
  ...kcb,
  id: "b2",
  code: "CASH",
  name: "Cash box",
  bankName: null,
  accountNumberLast4: null,
  glAccountCode: "1020",
};
const transfer = {
  id: "e1",
  number: "BNK-000001",
  bankAccountCode: "KCB",
  kind: "Transfer",
  entryDate: "2026-12-03",
  amount: 3000,
  counterAccountCode: "1020",
  toBankAccountCode: "CASH",
  description: "Float",
  reference: null,
  journalId: null,
  status: "Pending",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  createdBy: "bob",
  createdAt: "2026-12-03T08:00:00Z",
};
const fee = {
  id: "s1",
  lineDate: "2026-12-05",
  description: "LEDGER FEE",
  reference: null,
  amount: -250,
  matchedJournalLineId: null as string | null,
};
const deposit = { ...fee, id: "s2", description: "DEPOSIT", amount: 500 };
const book = {
  journalLineId: "j1",
  journalNumber: 7,
  entryDate: "2026-12-04",
  description: "Bank charges",
  amount: -250,
  matched: false,
};
const reconciliation = {
  bankAccountCode: "KCB",
  asOf: "2026-12-31",
  bookBalance: 9750,
  statementBalance: 10250,
  unmatchedBookTotal: -250,
  unmatchedStatementTotal: 250,
  difference: 0,
  unmatchedBookLines: [book],
  unmatchedStatementLines: [fee, deposit],
};
const lists = {
  "GET /api/v1/ledger/bank/accounts": [kcb, till],
  "GET /api/v1/ledger/accounts": [
    { id: "a1", code: "1010", name: "Bank", type: "Asset", isActive: true },
    { id: "a2", code: "1020", name: "Cash", type: "Asset", isActive: true },
    { id: "a3", code: "6100", name: "Bank charges", type: "Expense", isActive: true },
  ],
  "GET /api/v1/ledger/bank/accounts/KCB/reconciliation": reconciliation,
  "GET /api/v1/ledger/bank/accounts/KCB/statement-lines": [fee, deposit],
  "GET /api/v1/ledger/bank/entries": [] as (typeof transfer)[],
};
const rowOf = async (text: string) => {
  const found = (await screen.findAllByRole("row")).find((r) => r.textContent?.includes(text));
  if (!found) throw new Error(`no row ${text}`);
  return found;
};

it("adds a cash box without bank details", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/bank/accounts": { ...till, code: "PETTY" } });
  show(<AccountsScreen />);
  await user.click(await screen.findByRole("button", { name: "New bank account" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^Name/), "Petty cash");
  await user.type(within(dialog).getByLabelText(/^Code/), "petty");
  await pick(user, within(dialog).getByRole("combobox", { name: /Ledger account/ }), "cash");
  await user.click(within(dialog).getByRole("button", { name: "Save bank account" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/bank/accounts/PETTY"));
  expect(sent("POST /api/v1/ledger/bank/accounts")).toEqual({
    code: "PETTY",
    name: "Petty cash",
    bankName: null,
    accountNumberLast4: null,
    glAccountCode: "1020",
  });
});

it("shows a transfer as money out on one account and money in on the other", async () => {
  answers({
    ...lists,
    "GET /api/v1/ledger/bank/entries": [transfer],
    "GET /api/v1/ledger/bank/accounts/CASH/reconciliation": { ...reconciliation, bankAccountCode: "CASH" },
  });
  params = { code: "KCB" };
  const { unmount } = show(<AccountScreen />);
  expect(within(await rowOf("BNK-000001")).getByText("-3,000.00")).toBeVisible();
  expect(within(await rowOf("BNK-000001")).getByText("Cash box")).toBeVisible();
  unmount();
  params = { code: "CASH" };
  show(<AccountScreen />);
  expect(within(await rowOf("BNK-000001")).getByText("3,000.00")).toBeVisible();
  expect(within(await rowOf("BNK-000001")).getByText("KCB current")).toBeVisible();
});

it("sends only the other bank account for a transfer, also after another type was filled in", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/bank/entries": transfer });
  show(<NewEntryScreen />);
  await pick(user, await screen.findByRole("combobox", { name: /Paid from/ }), "kcb");
  await pick(user, screen.getByRole("combobox", { name: /What it is for/ }), "charges");
  await user.selectOptions(screen.getByLabelText(/^Type/), "Transfer");
  await user.click(screen.getByRole("combobox", { name: /Paid into/ }));
  expect(screen.getAllByRole("option").filter((o) => o.textContent?.includes("KCB"))).toEqual([]);
  await user.keyboard("cash{Enter}");
  await user.type(screen.getByLabelText(/^Amount/), "3,000");
  await user.type(screen.getByLabelText(/^Description/), "Float");
  await user.click(screen.getByRole("button", { name: "Save entry" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/bank/entries/e1"));
  expect(sent("POST /api/v1/ledger/bank/entries")).toMatchObject({
    kind: "Transfer",
    bankAccountCode: "KCB",
    toBankAccountCode: "CASH",
    counterAccountCode: null,
    amount: 3000,
  });
});

it("lets someone else approve an entry, not whoever entered it", async () => {
  permissions = ["fin.bank.approve"];
  params = { id: "e1" };
  answers({ ...lists, "GET /api/v1/ledger/bank/entries/e1": transfer });
  const { unmount } = show(<EntryScreen />);
  expect(await screen.findByRole("button", { name: "Approve" })).toBeVisible();
  unmount();
  answers({ ...lists, "GET /api/v1/ledger/bank/entries/e1": { ...transfer, createdBy: "ann" } });
  show(<EntryScreen />);
  expect(await screen.findByText(/someone else must approve/)).toBeVisible();
  expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
});

it("matches a statement line to the same amount in the books", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/bank/statement-lines/s1/match": fee });
  params = { code: "KCB" };
  show(<ReconciliationScreen />);
  expect(await screen.findByText(/Open items below: 3/)).toBeVisible();
  await user.click(within(await rowOf("LEDGER FEE")).getByRole("button", { name: "Match" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Match" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent("POST /api/v1/ledger/bank/statement-lines/s1/match")).toEqual({ journalLineId: "j1" });
});

it("books a statement line that is not in the books, with the bank's own figures", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/bank/entries": transfer });
  params = { code: "KCB" };
  show(<ReconciliationScreen />);
  await user.click(within(await rowOf("DEPOSIT")).getByRole("button", { name: "Enter in the books" }));
  const dialog = await screen.findByRole("dialog");
  await pick(user, within(dialog).getByRole("combobox", { name: /What it is from/ }), "charges");
  await user.click(within(dialog).getByRole("button", { name: "Save entry" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent("POST /api/v1/ledger/bank/entries")).toEqual({
    kind: "Receipt",
    bankAccountCode: "KCB",
    toBankAccountCode: null,
    counterAccountCode: "6100",
    entryDate: "2026-12-05",
    amount: 500,
    description: "DEPOSIT",
    reference: null,
  });
});

it("points to an entry that waits for approval instead of offering to book the line again", async () => {
  params = { code: "KCB" };
  answers({
    ...lists,
    "GET /api/v1/ledger/bank/entries": [{ ...transfer, kind: "Receipt", amount: 500 }],
  });
  show(<ReconciliationScreen />);
  const row = await rowOf("DEPOSIT");
  expect(await within(row).findByRole("link", { name: "BNK-000001 waits for approval" })).toBeVisible();
  expect(within(row).queryByRole("button", { name: "Enter in the books" })).toBeNull();
});

it("does not offer items matched after the date, and removes a line imported by mistake", async () => {
  const user = userEvent.setup();
  answers({
    ...lists,
    "GET /api/v1/ledger/bank/accounts/KCB/reconciliation": {
      ...reconciliation,
      unmatchedBookLines: [{ ...book, matched: true }],
    },
    "DELETE /api/v1/ledger/bank/statement-lines/s1": null,
  });
  params = { code: "KCB" };
  show(<ReconciliationScreen />);
  const row = await rowOf("LEDGER FEE");
  expect(within(row).queryByRole("button", { name: "Match" })).toBeNull();
  expect(within(await rowOf("Bank charges")).getByText("Matched after this date")).toBeVisible();
  await user.click(within(row).getByRole("button", { name: "Remove LEDGER FEE" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(calls()).toContain("DELETE /api/v1/ledger/bank/statement-lines/s1");
});

it("imports a pasted statement without the lines that are there already", async () => {
  const user = userEvent.setup();
  answers({ ...lists, "POST /api/v1/ledger/bank/accounts/KCB/statement-lines": [fee] });
  params = { code: "KCB" };
  show(<ReconciliationScreen />);
  await user.click(await screen.findByRole("button", { name: "Import statement" }));
  const dialog = await screen.findByRole("dialog");
  const submit = within(dialog).getByRole("button", { name: /^Import/ });
  expect(submit).toBeDisabled();
  await user.click(within(dialog).getByLabelText(/paste it/));
  await user.paste("Date,Details,Amount\n12/23/2026,WRONG,5");
  expect(within(dialog).getByRole("alert")).toHaveTextContent("Row 2: the date");
  expect(submit).toBeDisabled();
  await user.clear(within(dialog).getByLabelText(/paste it/));
  await user.paste("Date,Details,Amount\n05/12/2026,LEDGER FEE,-250\n06/12/2026,INTEREST,90");
  expect(within(dialog).getByLabelText("Leave out lines imported before (1)")).toBeChecked();
  await user.click(submit);
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent("POST /api/v1/ledger/bank/accounts/KCB/statement-lines")).toEqual({
    lines: [{ lineDate: "2026-12-06", description: "INTEREST", reference: null, amount: 90 }],
  });
});

it("only shows, without permission to change", async () => {
  permissions = [];
  answers(lists);
  params = { code: "KCB" };
  show(<ReconciliationScreen />);
  await rowOf("LEDGER FEE");
  for (const name of ["Match", "Import statement", "Match automatically", "Enter in the books"]) {
    expect(screen.queryByRole("button", { name })).toBeNull();
  }
});

it("waits for a choice between several accounts", async () => {
  const user = userEvent.setup();
  answers(lists);
  show(<ReconciliationScreen />);
  const control = await screen.findByRole("combobox", { name: /Bank account/ });
  await waitFor(() => expect(control).toHaveTextContent("Choose a bank account"));
  expect(screen.queryByRole("button", { name: "Import statement" })).toBeNull();
  await pick(user, control, "kcb");
  await user.click(await screen.findByRole("button", { name: "Import statement" }));
  expect(await screen.findByRole("dialog", { name: "Import a statement of KCB current" })).toBeVisible();
});

it("corrects a transfer that waits: both accounts and the amount are filled in", async () => {
  const user = userEvent.setup();
  params = { id: "e1" };
  const path = "/api/v1/ledger/bank/entries/e1";
  answers({
    "GET /api/v1/ledger/bank/accounts": [kcb, till],
    "GET /api/v1/ledger/accounts": [],
    [`GET ${path}`]: transfer,
    [`PUT ${path}`]: transfer,
  });
  show(<CorrectBankEntryScreen />);
  const amount = await screen.findByLabelText(/^Amount/);
  expect(amount).toHaveValue("3000");
  await user.clear(amount);
  await user.type(amount, "2,500");
  await user.click(screen.getByRole("button", { name: "Save correction" }));
  await waitFor(() => expect(open).toHaveBeenLastCalledWith("/ledger/bank/entries/e1"));
  expect(sent(`PUT ${path}`)).toMatchObject({
    kind: "Transfer",
    bankAccountCode: "KCB",
    toBankAccountCode: "CASH",
    amount: 2500,
    entryDate: "2026-12-03",
  });
});
