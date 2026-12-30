// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Employee, PayItem, PayrollRun, Payslip } from "@/lib/api/hr/payroll";
import { fakeBackend, pick, show } from "@/test/harness";
import EmployeeScreen from "./employee";
import EmployeesScreen from "./employees";
import PayItemScreen from "./pay-item";
import PayItemsScreen from "./pay-items";
import NewPayrollRunScreen, { nextMonth } from "./payroll-new";
import PayrollReturnsScreen, { problemTexts, schedule } from "./payroll-returns";
import PayrollRunScreen from "./payroll-run";
import PayslipScreen from "./payslip";
import { howText, rateOn } from "./shared";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
const setTitle = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
vi.mock("@/lib/documents/pdf", () => ({
  toPdf: async () => new Blob(["%PDF"]),
  fitsPdf: () => true,
  pdfRowLimit: 3000,
}));
const { answers, calls, sent } = fakeBackend();

const hr = "/api/v1/hr";
const ann: Employee = {
  hasGivenNotice: false,
  previousCode: null,
  id: "1",
  code: "E1",
  name: "Achieng Otieno",
  department: "Finance",
  jobTitle: "Accountant",
  hireDate: "2025-01-06",
  exitDate: null,
  basicSalary: 100000,
  taxNumbers: { kraPin: null, idNumber: "23456789", nssfNumber: null, shaNumber: null },
  payItems: [
    { payItemCode: "HOUSE", amount: 20000 },
    { payItemCode: "OLD", amount: 500 },
  ],
};
const gone: Employee = {
  ...ann,
  id: "2",
  code: "E2",
  name: "Left Long Ago",
  exitDate: "2025-11-30",
  payItems: [],
};
const house: PayItem = {
  byDaysPaid: false,
  tax: null,
  id: "p1",
  code: "HOUSE",
  name: "House allowance",
  kind: "Earning",
  method: "Fixed",
  basis: "Basic",
  taxable: true,
  reducesTaxable: false,
  appliesToAll: false,
  sequence: 1,
  expenseAccountCode: "6010",
  liabilityAccountCode: null,
  isActive: true,
  rates: [],
};
const paye: PayItem = {
  ...house,
  id: "p2",
  code: "PAYE",
  name: "Income tax",
  kind: "Deduction",
  method: "Bands",
  basis: "Taxable",
  taxable: false,
  appliesToAll: true,
  expenseAccountCode: null,
  liabilityAccountCode: "2320",
  rates: [
    {
      effectiveFrom: "2026-01-01",
      rate: null,
      cap: null,
      minimum: null,
      amount: null,
      relief: 2400,
      bands: [
        { from: 0, rate: 10 },
        { from: 24000, rate: 25 },
      ],
    },
  ],
};
const loan: PayItem = {
  ...paye,
  id: "p3",
  code: "LOAN",
  name: "Loan",
  method: "Fixed",
  basis: "Basic",
  appliesToAll: false,
  rates: [],
};
const old: PayItem = { ...house, id: "p4", code: "OLD", name: "Old allowance", isActive: false };
const slip: Payslip = {
  fullBasic: null,
  workingDays: 0,
  notEmployedDays: 0,
  unpaidLeaveDays: 0,
  absentDays: 0,
  suspendedDays: 0,
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  basic: 100000,
  gross: 120000,
  taxable: 115000,
  deductions: 31883.35,
  employerCost: 5000,
  net: 88116.65,
  lines: [
    { payItemCode: "HOUSE", payItemName: "House allowance", kind: "Earning", amount: 20000 },
    { payItemCode: "PAYE", payItemName: "Income tax", kind: "Deduction", amount: 31883.35 },
    { payItemCode: "PENSER", payItemName: "Pension (employer)", kind: "EmployerCost", amount: 5000 },
  ],
};
const run: PayrollRun = {
  departureId: null,
  held: [],
  id: "r1",
  number: "PAY-000001",
  period: "2026-11-01",
  payDate: "2026-11-28",
  grossTotal: 120000,
  deductionsTotal: 31883.35,
  employerCostTotal: 5000,
  netTotal: 88116.65,
  journalId: null,
  postingError: null,
  status: "Pending",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  changedBy: "bob",
  payslips: [slip],
};
const lists = {
  [`GET ${hr}/employees`]: [ann, gone],
  [`GET ${hr}/employees/E1`]: ann,
  [`GET ${hr}/contracts`]: { contracts: [], without: [], remindDays: 30, mostProbationMonths: 12 },
  [`GET ${hr}/pay-items`]: [house, loan, old, paye],
  [`GET ${hr}/accounts`]: [
    { code: "2320", name: "PAYE payable", type: "Liability" },
    { code: "6010", name: "Allowances", type: "Expense" },
  ],
  [`GET ${hr}/payroll-runs`]: [{ ...run, payslips: [] }],
  [`GET ${hr}/payroll-runs/r1`]: run,
};

const button = (name: string | RegExp) => screen.getByRole("button", { name });
const field = (name: RegExp) => screen.getByRole("textbox", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });

beforeEach(() => {
  URL.createObjectURL = () => "blob:x";
  URL.revokeObjectURL = () => {};
  open.mockReset();
  params = { code: "E1", id: "r1" };
  permissions = [
    "hr.employees.view",
    "hr.employees.edit",
    "hr.pay_items.edit",
    "hr.payroll.view",
    "hr.payroll.run",
    "hr.payroll.approve",
  ];
});

it("lists who works here, and who left only when asked", async () => {
  const user = userEvent.setup();
  answers(lists);
  show(<EmployeesScreen />);
  await user.click(await screen.findByRole("button", { name: "Achieng Otieno" }));
  expect(open).toHaveBeenCalledWith("/hr/employees/E1");
  expect(screen.queryByRole("button", { name: "Left Long Ago" })).toBeNull();
  await user.selectOptions(combo(/^Show/), "Left");
  expect(button("Left Long Ago")).toBeVisible();
  expect(screen.queryByRole("button", { name: "Achieng Otieno" })).toBeNull();
});

it("adds an employee and opens the page", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${hr}/employees`]: { ...ann, code: "E9", name: "New One" } });
  show(<EmployeesScreen />);
  await user.click(await screen.findByRole("button", { name: "New employee" }));
  await user.type(field(/^Name/), " New One ");
  await user.type(field(/^Staff number/), "e9");
  fireEvent.change(screen.getByLabelText(/^Started on/), { target: { value: "2026-12-01" } });
  await user.type(field(/^Basic salary/), "45,000");
  await user.click(button("Save employee"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/employees/E9"));
  expect(sent(`POST ${hr}/employees`)).toEqual({
    code: "E9",
    name: "New One",
    department: null,
    jobTitle: null,
    hireDate: "2026-12-01",
    exitDate: null,
    basicSalary: 45000,
  });
});

it("changes an employee's own pay items, without those for everyone or switched off", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`PUT ${hr}/employees/E1/pay-items`]: ann });
  show(<EmployeeScreen />);
  await user.click(await screen.findByRole("tab", { name: "Pay items" }));
  expect((await screen.findAllByText("20,000.00"))[0]).toBeVisible();
  expect(screen.getAllByText("2 bands of taxable pay")[0]).toBeVisible(); // for everyone, so also for her
  expect(screen.queryByText("Old allowance")).toBeNull();
  await user.click(button("Change pay items"));
  expect(screen.getByText(/taken away when you save: OLD/)).toBeVisible();
  await user.click(button("Add line"));
  const items = screen.getAllByRole("combobox", { name: /Pay item/ });
  await user.click(items[1] as HTMLElement);
  await waitFor(() => expect(screen.getByRole("option", { name: /Loan/ })).toBeVisible());
  expect(screen.queryByRole("option", { name: /Income tax|Old|House/ })).toBeNull();
  await user.keyboard("loan{Enter}");
  await user.type(screen.getAllByRole("textbox", { name: /Amount/ })[1] as HTMLElement, "3,000");
  await user.click(button("Save pay items"));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`PUT ${hr}/employees/E1/pay-items`)).toEqual({
    items: [
      { payItemCode: "HOUSE", amount: 20000 },
      { payItemCode: "LOAN", amount: 3000 },
    ],
  });
});

it("shows no pay details to someone who may only see employees", async () => {
  permissions = ["hr.employees.view"];
  answers(lists);
  show(<EmployeeScreen />);
  expect(await screen.findByText("Accountant")).toBeVisible();
  expect(screen.getAllByRole("tab").map((t) => t.textContent)).toEqual(["Contracts"]);
  expect(screen.queryByRole("button", { name: "Edit" })).toBeNull();
  expect(calls().filter((c) => /pay|tax/.test(c))).toEqual([]);
});

it("offers for each kind of pay item only what it can be", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${hr}/pay-items`]: { ...paye, code: "PENS", name: "Pension" } });
  show(<PayItemsScreen />);
  await user.click(await screen.findByRole("button", { name: "New pay item" }));
  const dialog = within(screen.getByRole("dialog"));
  expect(dialog.queryByRole("option", { name: "Percent in bands" })).toBeNull(); // not for an earning
  await user.type(field(/^Name/), "Pension");
  await user.type(field(/^Code/), "pens");
  await user.selectOptions(combo(/^Kind/), "Deduction");
  await user.selectOptions(combo(/^Worked out as/), "Percent");
  await user.selectOptions(combo(/^Percent of/), "Taxable pay");
  await user.click(screen.getByRole("checkbox", { name: "Taken before tax" }));
  expect(combo(/^Percent of/)).toHaveValue("Basic"); // what lowers taxable pay cannot be worked out from it
  await user.selectOptions(combo(/^Percent of/), "Gross pay");
  await user.click(screen.getByRole("checkbox", { name: "For every employee" }));
  expect(screen.queryByRole("combobox", { name: /Expense account/ })).toBeNull();
  await pick(user, combo(/^Owed account/), "2320");
  await user.selectOptions(combo(/^Goes on the return of/), "NSSF");
  expect(screen.queryByRole("option", { name: "PAYE" })).toBeNull(); // income tax goes by bands
  await user.click(button("Save pay item"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/pay-items/PENS"));
  expect(sent(`POST ${hr}/pay-items`)).toEqual({
    code: "PENS",
    byDaysPaid: false,
    name: "Pension",
    kind: "Deduction",
    method: "Percent",
    basis: "Gross",
    taxable: false,
    reducesTaxable: true,
    appliesToAll: true,
    sequence: 1,
    expenseAccountCode: null,
    liabilityAccountCode: "2320",
    tax: "Pension",
  });
});

it("adds a tax rate starting from the last one", async () => {
  params = { code: "PAYE" };
  const user = userEvent.setup();
  answers({ ...lists, [`POST ${hr}/pay-items/PAYE/rates`]: paye });
  show(<PayItemScreen />);
  expect((await screen.findAllByText("0.00 to 24,000.00: 10%"))[0]).toBeVisible();
  expect(screen.getAllByText("Above 24,000.00: 25%")[0]).toBeVisible();
  await user.click(button("New rate"));
  fireEvent.change(screen.getByLabelText(/^From/), { target: { value: "2027-01-01" } });
  await user.click(button("Add line"));
  await user.type(screen.getAllByRole("textbox", { name: /Pay from/ })[2] as HTMLElement, "32,333");
  await user.type(screen.getAllByRole("textbox", { name: /Percent/ })[2] as HTMLElement, "30");
  await user.click(button("Save rate"));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${hr}/pay-items/PAYE/rates`)).toEqual({
    effectiveFrom: "2027-01-01",
    rate: null,
    cap: null,
    minimum: null,
    amount: null,
    relief: 2400,
    bands: [
      { from: 0, rate: 10 },
      { from: 24000, rate: 25 },
      { from: 32333, rate: 30 },
    ],
  });
});

it("warns that payroll cannot run while a pay item has no rate", async () => {
  params = { code: "PAYE" };
  answers({ ...lists, [`GET ${hr}/pay-items`]: [{ ...paye, rates: [] }] });
  show(<PayItemScreen />);
  expect(await screen.findByText("Add one: payroll cannot run without it.")).toBeVisible();
});

it("says how a pay item is worked out, by the rate of the day", () => {
  const rate = (effectiveFrom: string, percent: number, cap: number | null) => ({
    effectiveFrom,
    rate: percent,
    cap,
    minimum: null,
    amount: null,
    relief: null,
    bands: [],
  });
  const pension: PayItem = {
    ...paye,
    method: "Percent",
    basis: "Gross",
    rates: [rate("2020-01-01", 6, 6480), rate("2099-01-01", 7, null)],
  };
  expect(howText(pension)).toBe("6% of gross pay, at most 6,480.00");
  expect(rateOn(pension, "2099-01-31")?.rate).toBe(7);
  expect(rateOn(pension, "2019-12-31")).toBeUndefined();
  expect(howText({ ...pension, rates: [] })).toBe("No rate yet");
  expect(howText(house)).toBe("Amount per employee");
  const health = { ...rate("2024-10-01", 2.75, null), minimum: 300 };
  expect(howText({ ...pension, rates: [health] })).toBe("2.75% of gross pay, at least 300.00");
  const head = { ...rate("2024-01-01", 0, null), rate: null, amount: 50 };
  expect(howText({ ...pension, method: "Flat", rates: [head] })).toBe("50.00 per employee paid");
});

it("runs the month after the last one, after a look at the payslips", async () => {
  const user = userEvent.setup();
  const december = { ...run, id: "r2", number: "PAY-000002", period: "2026-12-01" };
  answers({
    ...lists,
    [`GET ${hr}/payroll-runs/preview`]: (q: URLSearchParams) => ({ ...run, period: q.get("period") }),
    [`POST ${hr}/payroll-runs`]: december,
  });
  show(<NewPayrollRunScreen />);
  await user.click(await screen.findByRole("button", { name: "Achieng Otieno" }));
  const dialog = within(await screen.findByRole("dialog"));
  expect(dialog.getByRole("row", { name: "Net pay 88,116.65" })).toBeVisible();
  await user.keyboard("{Escape}");
  expect(screen.getByLabelText(/^Pay date/)).toHaveValue("2026-12-31");
  await user.click(button("Save Dec 2026 payroll"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/payroll-runs/r2"));
  expect(sent(`POST ${hr}/payroll-runs`)).toEqual({ period: "2026-12-01", payDate: "2026-12-31" });
});

it("does not run a month twice", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`GET ${hr}/payroll-runs/preview`]: { ...run, period: "2026-12-01" } });
  show(<NewPayrollRunScreen />);
  await screen.findByRole("button", { name: /^Save Dec 2026/ });
  await user.selectOptions(combo(/^Month/), "November");
  expect(await screen.findByText("Payroll for Nov 2026 is already there.")).toBeVisible();
  expect(screen.getByRole("link", { name: "PAY-000001" })).toHaveAttribute("href", "/hr/payroll-runs/r1");
  expect(screen.queryByRole("button", { name: /^Save/ })).toBeNull();
});

it("takes the month after the last run that counts", () => {
  expect(nextMonth([run, { period: "2026-12-01", status: "Rejected", departureId: null }])).toBe(
    "2026-12-01",
  );
  expect(nextMonth([{ period: "2026-12-01", status: "Approved", departureId: null }, run])).toBe(
    "2027-01-01",
  );
  expect(nextMonth([])).toMatch(/^\d{4}-\d\d-01$/);
});

it("approves a run, and posts it again after the ledger refused", async () => {
  const user = userEvent.setup();
  let now: PayrollRun = run;
  answers({
    ...lists,
    [`GET ${hr}/payroll-runs/r1`]: () => now,
    [`POST ${hr}/payroll-runs/r1/approve`]: () => {
      now = { ...run, status: "Approved", postingError: "Period 2026-11 is closed." };
      return now;
    },
    [`POST ${hr}/payroll-runs/r1/post`]: () => {
      now = { ...now, journalId: "j1", postingError: null };
      return now;
    },
  });
  show(<PayrollRunScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  expect(await screen.findByText("Period 2026-11 is closed.")).toBeVisible();
  await user.click(button("Post again"));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Post again" }));
  expect(await screen.findByText("Posted")).toBeVisible();
});

it("shows one employee's payslip and previews it, from basic salary to net pay", async () => {
  answers(lists);
  show(<PayslipScreen />);
  expect(await screen.findByRole("row", { name: "Gross pay 120,000.00" })).toBeVisible();
  expect(screen.getByRole("row", { name: "Income tax 31,883.35" })).toBeVisible();
  expect(screen.getByRole("row", { name: "Net pay 88,116.65" })).toBeVisible();
  expect(screen.getByRole("row", { name: "Pension (employer) 5,000.00" })).toBeVisible();
  const user = userEvent.setup();
  await user.click(button("Preview"));
  await user.click(await screen.findByRole("tab", { name: "Spreadsheet" }));
  expect(await screen.findByRole("row", { name: /Net pay 88,116.65$/ })).toBeVisible();
  expect(screen.getByRole("button", { name: "Download PDF" })).toBeVisible();
});

const accounts = {
  [`GET ${hr}/accounts`]: [
    { code: "2310", name: "Statutory", type: "Liability" },
    { code: "2320", name: "PAYE payable", type: "Liability" },
    { code: "6020", name: "Employer costs", type: "Expense" },
  ],
};

it("adds the Kenyan deductions that are missing, on the accounts chosen", async () => {
  const user = userEvent.setup();
  const marked: PayItem = { ...paye, tax: "IncomeTax" };
  answers({ ...lists, ...accounts, [`GET ${hr}/pay-items`]: [marked], [`POST ${hr}/pay-items/kenya`]: [] });
  show(<PayItemsScreen />);
  await user.click(await screen.findByRole("button", { name: "Add Kenyan deductions" }));
  expect(screen.queryByRole("combobox", { name: /^PAYE: owed/ })).toBeNull(); // it is there already
  await pick(user, combo(/^Expense account/), "6020");
  for (const tax of [/^NSSF: owed/, /^SHIF: owed/, /^Housing levy: owed/]) {
    await pick(user, combo(tax), "2310");
  }
  expect(button("Add")).toBeDisabled();
  await pick(user, combo(/^NITA levy: owed/), "2310");
  await user.click(button("Add"));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${hr}/pay-items/kenya`)).toEqual({
    expenseAccountCode: "6020",
    incomeTaxAccountCode: "2320",
    pensionAccountCode: "2310",
    healthAccountCode: "2310",
    housingLevyAccountCode: "2310",
    trainingLevyAccountCode: "2310",
  });
});

it("asks to say first which tax an older item is for", async () => {
  const user = userEvent.setup();
  answers({ ...lists, ...accounts });
  show(<PayItemsScreen />);
  await user.click(await screen.findByRole("button", { name: "Add Kenyan deductions" }));
  expect(screen.getByText(/^Income tax: already there/)).toBeVisible();
  expect(button("Add")).toBeDisabled();
});

it("keeps an employee's tax numbers", async () => {
  const user = userEvent.setup();
  answers({ ...lists, [`PUT ${hr}/employees/E1/tax-numbers`]: ann });
  show(<EmployeeScreen />);
  await user.click(await screen.findByRole("button", { name: "Tax numbers" }));
  await user.type(field(/^KRA PIN/), "a012345678b");
  await user.clear(field(/^ID number/));
  await user.click(button("Save"));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`PUT ${hr}/employees/E1/tax-numbers`)).toEqual({
    kraPin: "A012345678B",
    idNumber: null,
    nssfNumber: null,
    shaNumber: null,
  });
});

const line = {
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  numbers: { kraPin: "A012345678B", idNumber: "23456789", nssfNumber: null, shaNumber: null },
  basic: 50000,
  gross: 60000,
  taxable: 53850,
  taxCharged: 10938.35,
  relief: 2400,
  incomeTax: 8538.35,
  pensionEmployee: 3600,
  pensionEmployer: 3600,
  health: 1650,
  housingLevyEmployee: 900,
  housingLevyEmployer: 900,
  trainingLevy: 50,
};

it("shows what a month's payroll owes, to whom, and what is missing to file it", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${hr}/payroll-returns/2026/11`]: {
      period: "2026-11-01",
      dueOn: "2026-12-09",
      runs: ["PAY-000001"],
      totals: [{ tax: "Pension", employee: 7200, employer: 7200, total: 14400 }],
      lines: [line, { ...line, employeeCode: "E2", employeeName: "Brian Mwangi" }],
      problems: [
        { problem: "NoNssfNumber", what: "Achieng Otieno" },
        { problem: "NoNssfNumber", what: "Brian Mwangi" },
      ],
    },
    [`GET ${hr}/payroll-returns/2026/10`]: {
      period: "2026-10-01",
      dueOn: "2026-11-09",
      runs: [],
      totals: [],
      lines: [],
      problems: [],
    },
  });
  vi.setSystemTime(new Date("2026-12-05T09:00:00"));
  show(<PayrollReturnsScreen />);
  expect(await screen.findByText("File and pay by 09 Dec 2026. From PAY-000001.")).toBeVisible();
  expect(screen.getByRole("row", { name: "NSSF, to NSSF 7,200.00 7,200.00 14,400.00" })).toBeVisible();
  expect(screen.getByText("No NSSF number: Achieng Otieno, Brian Mwangi.")).toBeVisible();
  const month = screen.getAllByRole("combobox")[0] as HTMLElement;
  await user.selectOptions(month, "10");
  expect(await screen.findByText(/^No approved payroll for Oct/)).toBeVisible();
  await user.selectOptions(month, "11");
  await user.click(await screen.findByRole("tab", { name: "NSSF" }));
  await user.click(within(screen.getByRole("tabpanel")).getByRole("button", { name: "Preview" }));
  await user.click(await screen.findByRole("tab", { name: "Spreadsheet" }));
  expect(await screen.findByRole("row", { name: /Total.*7,200.00 7,200.00 14,400.00$/ })).toBeVisible();
  vi.useRealTimers();
});

it("names the taxes nothing is set up for, and adds a schedule up to the cent", () => {
  expect(problemTexts([{ problem: "TaxNotSetUp", what: "Health" }])).toEqual([
    "No pay item goes on the return of: SHIF.",
  ]);
  const columns = [
    { accessorKey: "who", header: "Name" },
    {
      accessorKey: "due",
      header: "Due",
      meta: { numeric: true },
      cell: ({ row }: { row: { original: { due: number } } }) => row.original.due.toFixed(2),
    },
  ];
  const rows = [
    { who: "Ann", due: 0.1 },
    { who: "Ben", due: 0.2 },
  ];
  expect(schedule("List", "May", columns, rows).tables[0]?.total).toEqual(["Total", 0.3]);
});

it("shows the tax card of a year", async () => {
  const user = userEvent.setup();
  const year = new Date().getFullYear();
  answers({
    ...lists,
    [`GET ${hr}/employees/E1/tax-card/${year}`]: {
      employeeCode: "E1",
      employeeName: "Achieng Otieno",
      kraPin: null,
      year,
      months: [
        {
          period: `${year}-11-01`,
          basic: 50000,
          otherPay: 10000,
          gross: 60000,
          pension: 3600,
          health: 1650,
          housingLevy: 900,
          otherBeforeTax: 0,
          taxable: 53850,
          taxCharged: 10938.35,
          relief: 2400,
          incomeTax: 8538.35,
        },
      ],
    },
  });
  show(<EmployeeScreen />);
  await user.click(await screen.findByRole("tab", { name: "Tax card (P9)" }));
  expect((await screen.findAllByText("8,538.35"))[0]).toBeVisible();
  expect(button("Preview")).toBeVisible();
});
