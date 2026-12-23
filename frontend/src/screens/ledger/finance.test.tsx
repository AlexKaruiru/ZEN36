// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, pick, show } from "@/test/harness";
import BudgetScreen from "./budgets/budget";
import NewBudgetScreen from "./budgets/budget-new";
import { BalanceSheet, ProfitAndLoss, TrialBalance } from "./reports/statements";
import YearEndScreen from "./reports/year-end";
import CurrenciesScreen from "./setup/currencies";
import PostingRuleScreen from "./setup/posting-rule";
import NewPostingRuleScreen from "./setup/posting-rule-new";
import TaxCodeScreen from "./setup/tax-code";
import TaxCodesScreen from "./setup/tax-codes";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
const tab = { setTitle: () => {}, setUnsaved: () => {} };
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ ...tab, params }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  open.mockReset();
  permissions = [];
  params = {};
});

const L = "/api/v1/ledger";
const undecided = { verifiedBy: null, verifiedAt: null, verifierRemarks: null };
const account = (code: string, name: string, type: string) => ({
  id: code,
  code,
  name,
  type,
  isActive: true,
});
const kes = { id: "c1", code: "KES", name: "Kenya shilling", decimalPlaces: 2, isBase: true, isActive: true };
const usd = { ...kes, id: "c2", code: "USD", name: "US dollar", isBase: false };
const lists = {
  [`GET ${L}/accounts`]: [
    account("1010", "Bank", "Asset"),
    account("2200", "VAT payable", "Liability"),
    account("4000", "Sales", "Income"),
    account("6100", "Rent", "Expense"),
  ],
  [`GET ${L}/currencies`]: [kes, usd],
};
const row = (accountCode: string, accountName: string, amount: number) => ({
  accountCode,
  accountName,
  amount,
});
const cells = (name: RegExp) =>
  within(screen.getByRole("row", { name }))
    .getAllByRole("cell")
    .map((c) => c.textContent);

it("shows balances up to today, and movements once a first day is chosen", async () => {
  const user = userEvent.setup();
  const asked: (string | null)[] = [];
  answers({
    [`GET ${L}/reports/trial-balance`]: (query: URLSearchParams) => {
      asked.push(query.get("from"));
      return {
        from: query.get("from"),
        to: query.get("to"),
        rows: [
          { accountCode: "1010", accountName: "Bank", accountType: "Asset", debit: 500, credit: 0 },
          { accountCode: "4000", accountName: "Sales", accountType: "Income", debit: 0, credit: 500 },
        ],
        totalDebit: 500,
        totalCredit: 500,
      };
    },
  });
  show(<TrialBalance />);
  await screen.findByRole("table", { name: "Trial balance" });
  expect(cells(/^1010 Bank/)).toEqual(["500.00", ""]);
  expect(cells(/^Total/)).toEqual(["500.00", "500.00"]);
  await user.selectOptions(screen.getByLabelText("Period"), "Last year");
  await waitFor(() => expect(asked).toEqual([null, expect.stringMatching(/^\d{4}-01-01$/)]));
  expect(screen.getByText(/between the two days/)).toBeVisible();
});

it("calls a loss a loss", async () => {
  answers({
    [`GET ${L}/reports/profit-and-loss`]: {
      from: "2026-01-01",
      to: "2026-12-31",
      income: [],
      totalIncome: 0,
      expenses: [row("6100", "Rent", 300)],
      totalExpenses: 300,
      netProfit: -300,
    },
  });
  show(<ProfitAndLoss />);
  await screen.findByRole("table", { name: "Profit and loss" });
  expect(cells(/^Net loss/)).toEqual(["-300.00"]);
  expect(screen.getByText("Nothing in this period")).toBeVisible();
});

it("adds up both sides of the balance sheet, and warns when they differ", async () => {
  const sheet = {
    asOf: "2026-12-23",
    assets: [row("1010", "Bank", 0.3)],
    totalAssets: 0.3,
    liabilities: [row("2200", "VAT payable", 0.1)],
    totalLiabilities: 0.1,
    equity: [],
    currentEarnings: 0.2,
    totalEquity: 0.2,
    difference: 0,
  };
  answers({ [`GET ${L}/reports/balance-sheet`]: sheet });
  const { unmount } = show(<BalanceSheet />);
  await screen.findByRole("table", { name: "Balance sheet" });
  expect(cells(/^Liabilities and equity/)).toEqual(["0.30"]);
  expect(cells(/^Profit not closed yet/)).toEqual(["0.20"]);
  expect(screen.queryByText(/differ by/)).toBeNull();
  unmount();
  answers({ [`GET ${L}/reports/balance-sheet`]: { ...sheet, difference: 5 } });
  show(<BalanceSheet />);
  expect(await screen.findByText(/differ by 5.00/)).toBeVisible();
});

it("closes the year shown, after asking", async () => {
  const user = userEvent.setup();
  const preview = {
    yearEnd: "2025-12-31",
    retainedEarningsAccountCode: "2200",
    netProfit: 200,
    lines: [
      { accountCode: "4000", debit: 200, credit: 0 },
      { accountCode: "2200", debit: 0, credit: 200 },
    ],
    journalId: null,
    journalNumber: null,
  };
  answers({
    ...lists,
    [`GET ${L}/year-end-close/preview`]: preview,
    [`POST ${L}/year-end-close`]: { ...preview, journalId: "j9", journalNumber: 9 },
  });
  show(<YearEndScreen />);
  await screen.findByRole("row", { name: /^4000 Sales/ });
  expect(cells(/^4000 Sales/)).toEqual(["200.00", ""]);
  await user.click(screen.getByRole("button", { name: "Close the year" }));
  expect(calls()).not.toContain(`POST ${L}/year-end-close`);
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Close the year" }));
  expect(await screen.findByText(/is closed with journal 9/)).toBeVisible();
  expect(screen.getByRole("link", { name: "Open journal" })).toHaveAttribute("href", "/ledger/journals/j9");
  expect(calls().filter((c) => c.startsWith(`GET ${L}/year-end-close/preview`))).toHaveLength(1);
  expect(sent(`POST ${L}/year-end-close`).yearEnd).toMatch(/^\d{4}-12-31$/);
  expect(screen.queryByRole("button", { name: "Close the year" })).toBeNull();
});

const budget = {
  id: "b1",
  code: "FY27",
  name: "Budget 2027",
  startMonth: "2027-01-01",
  months: 3,
  endDate: "2027-03-31",
  total: 400,
  status: "Pending",
  ...undecided,
  changedBy: "bob",
  lines: [
    { accountCode: "4000", amounts: [100, 100, 100], total: 300 },
    { accountCode: "6100", amounts: [50, 0, 50], total: 100 },
  ],
};
const vs = (accountCode: string, accountName: string, accountType: string) => ({
  accountCode,
  accountName,
  accountType,
  budget: 100,
  actual: 120,
  variance: -20,
  usedPercent: 120,
});

it("plans one account evenly and another by month", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${L}/budgets`]: budget });
  show(<NewBudgetScreen />);
  await user.type(await screen.findByLabelText(/^Code/), "fy27");
  await user.type(screen.getByLabelText(/^Name/), "Budget 2027");
  await user.selectOptions(screen.getByLabelText(/^Months/), "3");
  await pick(user, screen.getByRole("combobox", { name: /line 1/ }), "sales");
  await pick(user, screen.getByRole("combobox", { name: /line 2/ }), "rent");
  const [first, second] = screen.getAllByLabelText(/^Total for the budget/);
  if (!first || !second) throw new Error("two lines");
  await user.type(first, "300");
  await user.type(second, "100");
  await user.click(screen.getAllByRole("button", { name: "By month" })[1] as HTMLElement);
  const february = screen.getByLabelText(/^Feb/);
  expect(february).toHaveValue("33.33");
  await user.clear(february);
  await user.type(february, "50");
  expect(second).toHaveValue("116.67");
  await user.click(screen.getByRole("button", { name: "Save budget" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/budgets/FY27"));
  expect(sent(`POST ${L}/budgets`)).toMatchObject({
    code: "FY27",
    name: "Budget 2027",
    months: 3,
    startMonth: expect.stringMatching(/-01-01$/),
    lines: [
      { accountCode: "4000", total: 300 },
      { accountCode: "6100", amounts: [33.33, 50, 33.34] },
    ],
  });
});

it("compares a budget with whole months, and marks only overspending", async () => {
  const user = userEvent.setup();
  params = { code: "FY27" };
  const asked: string[] = [];
  answers({
    ...lists,
    [`GET ${L}/budgets/FY27`]: budget,
    [`GET ${L}/budgets/FY27/vs-actual`]: (query: URLSearchParams) => {
      asked.push(`${query.get("from")} ${query.get("to")}`);
      return { rows: [vs("4000", "Sales", "Income"), vs("6100", "Rent", "Expense")] };
    },
  });
  show(<BudgetScreen />);
  const table = await screen.findByRole("table", { name: "Budget and actual" });
  const [income, expense] = within(table).getAllByText("120%");
  expect(expense?.className).toContain("danger");
  expect(income?.className).not.toContain("danger");
  await user.selectOptions(screen.getByLabelText("To"), "Feb 2027");
  await waitFor(() => expect(asked).toEqual(["2027-01-01 2027-03-31", "2027-01-01 2027-02-28"]));
});

it("sends a budget back with a reason, but not by whoever changed it", async () => {
  const user = userEvent.setup();
  permissions = ["fin.budgets.approve"];
  params = { code: "FY27" };
  const routes = {
    ...lists,
    [`GET ${L}/budgets/FY27/vs-actual`]: { rows: [] },
    [`POST ${L}/budgets/FY27/return`]: { ...budget, status: "Returned" },
  };
  answers({ ...routes, [`GET ${L}/budgets/FY27`]: { ...budget, changedBy: "ann" } });
  const { unmount } = show(<BudgetScreen />);
  expect(await screen.findByText(/someone else must approve/)).toBeVisible();
  unmount();
  answers({ ...routes, [`GET ${L}/budgets/FY27`]: budget });
  show(<BudgetScreen />);
  await user.click(await screen.findByRole("button", { name: "Send back" }));
  const dialog = screen.getByRole("dialog");
  await user.type(within(dialog).getByLabelText(/^Reason/), "Rent is too low");
  await user.click(within(dialog).getByRole("button", { name: "Send back" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${L}/budgets/FY27/return`)).toEqual({ remarks: "Rent is too low" });
});

it("names who entered a budget, also once decided, and leaves it out when unknown", async () => {
  params = { code: "FY27" };
  const routes = { ...lists, [`GET ${L}/budgets/FY27/vs-actual`]: { rows: [] } };
  answers({ ...routes, [`GET ${L}/budgets/FY27`]: budget });
  const waiting = show(<BudgetScreen />);
  expect(await screen.findByText("Entered by")).toBeVisible();
  waiting.unmount();
  const approved = { ...budget, status: "Approved", verifiedBy: "bob", verifiedAt: "2026-12-23T09:00:00Z" };
  answers({ ...routes, [`GET ${L}/budgets/FY27`]: approved });
  const decided = show(<BudgetScreen />);
  expect(await screen.findByText("Approved by")).toBeVisible();
  expect(screen.getByText("Entered by")).toBeVisible();
  decided.unmount();
  answers({ ...routes, [`GET ${L}/budgets/FY27`]: { ...approved, changedBy: null } });
  show(<BudgetScreen />);
  expect(await screen.findByText("Approved by")).toBeVisible();
  expect(screen.queryByText("Entered by")).toBeNull();
});

const vat = {
  id: "t1",
  code: "VAT 16%",
  name: "VAT",
  rate: 16,
  outputAccountCode: "2200",
  inputAccountCode: "1010",
  isActive: true,
  status: "Approved",
  ...undecided,
  changedBy: "bob",
};

it("asks for tax accounts only when there is tax", async () => {
  const user = userEvent.setup();
  permissions = ["fin.setup.edit"];
  answers({ ...lists, [`GET ${L}/tax-codes`]: [], [`POST ${L}/tax-codes`]: { ...vat, code: "ZERO" } });
  show(<TaxCodesScreen />);
  await user.click(await screen.findByRole("button", { name: "New tax code" }));
  await user.type(screen.getByLabelText(/^Rate/), "16");
  expect(screen.getByRole("combobox", { name: /Tax on sales/ })).toBeVisible();
  await user.clear(screen.getByLabelText(/^Rate/));
  await user.type(screen.getByLabelText(/^Rate/), "0");
  expect(screen.queryByRole("combobox", { name: /Tax on sales/ })).toBeNull();
  await user.type(screen.getByLabelText(/^Code/), "zero");
  await user.type(screen.getByLabelText(/^Name/), "Zero rated");
  await user.click(screen.getByRole("button", { name: "Save tax code" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/setup/tax-codes/ZERO"));
  expect(sent(`POST ${L}/tax-codes`)).toEqual({
    code: "ZERO",
    name: "Zero rated",
    rate: 0,
    outputAccountCode: null,
    inputAccountCode: null,
  });
});

it("opens a tax code whose code has spaces and signs", async () => {
  const user = userEvent.setup();
  permissions = ["fin.setup.edit"];
  params = { code: encodeURIComponent(vat.code) };
  const path = `${L}/tax-codes/VAT%2016%25/deactivate`;
  answers({ ...lists, [`GET ${L}/tax-codes`]: [vat], [`POST ${path}`]: { ...vat, isActive: false } });
  show(<TaxCodeScreen />);
  await user.click(await screen.findByRole("button", { name: "Deactivate" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Deactivate" }));
  await waitFor(() => expect(calls()).toContain(`POST ${path}`));
});

const rate = {
  id: "x1",
  currencyCode: "USD",
  rateDate: "2026-12-01",
  rate: 129.12345678,
  status: "Pending",
  ...undecided,
  changedBy: "bob",
};

it("keeps the base currency, and adds and approves rates with all their decimals", async () => {
  const user = userEvent.setup();
  permissions = ["fin.setup.edit", "fin.setup.approve"];
  answers({
    ...lists,
    [`GET ${L}/exchange-rates`]: [rate],
    [`POST ${L}/exchange-rates`]: rate,
    [`POST ${L}/exchange-rates/x1/approve`]: { ...rate, status: "Approved" },
  });
  show(<CurrenciesScreen />);
  const table = await screen.findByRole("table", { name: "Exchange rates" });
  expect(within(table).getByText("129.12345678")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Deactivate KES" })).toBeNull();
  await user.click(within(table).getByRole("button", { name: "Approve" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(calls()).toContain(`POST ${L}/exchange-rates/x1/approve`);
  await user.click(screen.getByRole("button", { name: "New rate" }));
  await user.type(screen.getByLabelText(/^1 USD in KES/), "130.25");
  await user.click(screen.getByRole("button", { name: "Save rate" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${L}/exchange-rates`)).toMatchObject({ currencyCode: "USD", rate: 130.25 });
});

it("makes the first currency the one of the books", async () => {
  const user = userEvent.setup();
  permissions = ["fin.setup.edit"];
  answers({ [`GET ${L}/currencies`]: [], [`POST ${L}/currencies`]: kes });
  show(<CurrenciesScreen />);
  await user.click(await screen.findByRole("button", { name: "New currency" }));
  expect(screen.getByText(/can never change/)).toBeVisible();
  await user.type(screen.getByLabelText(/^Code/), "kes");
  await user.type(screen.getByLabelText(/^Name/), "Kenya shilling");
  await user.click(screen.getByRole("button", { name: "Save currency" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${L}/currencies`)).toEqual({
    code: "KES",
    name: "Kenya shilling",
    decimalPlaces: 2,
    isBase: true,
  });
});

const rule = {
  id: "r1",
  code: "sales.invoice",
  description: "Sales invoice",
  status: "Approved",
  ...undecided,
  changedBy: "bob",
  lines: [
    { lineNo: 1, side: "Debit", accountCode: "1010", amountKey: "gross", memo: null },
    { lineNo: 2, side: "Credit", accountCode: "4000", amountKey: "net", memo: "Sale" },
  ],
};

it("adds a posting rule", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${L}/posting-rules`]: { ...rule, status: "Pending" } });
  show(<NewPostingRuleScreen />);
  await user.type(screen.getByLabelText(/^Code/), "Sales.Invoice");
  await user.type(screen.getByLabelText(/^Description/), "Sales invoice");
  await waitFor(() => expect(calls()).toContain(`GET ${L}/accounts`));
  await pick(user, screen.getByRole("combobox", { name: /Account, line 1/ }), "bank");
  await pick(user, screen.getByRole("combobox", { name: /Account, line 2/ }), "sales");
  const [first, second] = screen.getAllByRole("combobox", { name: /^Amount/ });
  await user.type(first as HTMLElement, "Gross");
  await user.type(second as HTMLElement, "gross");
  await user.click(screen.getByRole("button", { name: "Save posting rule" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/setup/posting-rules/sales.invoice"));
  expect(sent(`POST ${L}/posting-rules`)).toEqual({
    code: "sales.invoice",
    description: "Sales invoice",
    lines: [
      { side: "Debit", accountCode: "1010", amountKey: "gross", memo: null },
      { side: "Credit", accountCode: "4000", amountKey: "gross", memo: null },
    ],
  });
});

it("changes a posting rule in place, and Cancel leaves it as it was", async () => {
  const user = userEvent.setup();
  permissions = ["fin.setup.edit"];
  params = { code: "sales.invoice" };
  answers({
    ...lists,
    [`GET ${L}/posting-rules/sales.invoice`]: rule,
    [`PUT ${L}/posting-rules/sales.invoice`]: { ...rule, description: "Invoice", changedBy: "ann" },
  });
  show(<PostingRuleScreen />);
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  await user.type(screen.getByLabelText(/^Description/), "zzz");
  await user.click(screen.getByRole("button", { name: "Cancel" }));
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  const description = screen.getByLabelText(/^Description/);
  expect(description).toHaveValue("Sales invoice");
  await user.clear(description);
  await user.type(description, "Invoice");
  await user.click(screen.getByRole("button", { name: "Save posting rule" }));
  await waitFor(() => expect(screen.getByRole("button", { name: "Edit" })).toBeVisible());
  expect(sent(`PUT ${L}/posting-rules/sales.invoice`)).toEqual({
    description: "Invoice",
    lines: [
      { side: "Debit", accountCode: "1010", amountKey: "gross", memo: null },
      { side: "Credit", accountCode: "4000", amountKey: "net", memo: "Sale" },
    ],
  });
});
