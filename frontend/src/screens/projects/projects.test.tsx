// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Project, ProjectBilling, ProjectCost, TimeEntry } from "@/lib/api/projects/projects";
import { addDays, today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import TimeApprovalsScreen from "./approvals";
import ProjectBillingListScreen from "./billing-list";
import ProjectBillingScreen from "./billing-project";
import ProjectScreen from "./project";
import ProjectsScreen from "./projects";
import MyTimeScreen from "./time";

const open = vi.fn();
let permissions: string[] = [];
const setTitle = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { code: "WEB" }, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();

const prj = "/api/v1/prj";
const web: Project = {
  code: "WEB",
  name: "Customer website",
  manager: "ann",
  billing: "TimeAndMaterials",
  status: "Active",
  startDate: "2026-12-01",
  endDate: null,
  customerCode: "C1",
  customerName: "Acme Ltd",
  contractValue: 0,
  incomeAccountCode: "4700",
  taxCode: "V16",
  branch: null,
  budgetHours: 40,
  budgetCost: 60000,
  hours: 45,
  cost: 50000,
  billed: 0,
  unbilled: 77250,
  tasks: [
    {
      code: "DESIGN",
      name: "Design",
      budgetHours: 40,
      budgetCost: 60000,
      closed: false,
      hours: 45,
      cost: 50000,
    },
    { code: "OLD", name: "Old work", budgetHours: 0, budgetCost: 0, closed: true, hours: 0, cost: 0 },
  ],
  members: [{ userName: "ann", role: "Lead", costRate: 2000, billRate: 5000 }],
  milestones: [],
};
const fit: Project = {
  ...web,
  name: "Office fit-out",
  billing: "FixedPrice",
  contractValue: 900000,
  milestones: [
    {
      id: "m1",
      sequence: 1,
      name: "Deposit",
      dueDate: "2026-12-05",
      amount: 300000,
      status: "Reached",
      invoiceNumber: null,
    },
    {
      id: "m2",
      sequence: 2,
      name: "Handover",
      dueDate: "2027-01-31",
      amount: 500000,
      status: "Pending",
      invoiceNumber: null,
    },
  ],
};
const choices = {
  customers: [{ code: "C1", name: "Acme Ltd" }],
  incomeAccounts: [{ code: "4700", name: "Project income" }],
  taxCodes: [{ code: "V16", name: "VAT 16%" }],
  people: [
    { code: "ann", name: "Ann" },
    { code: "ben", name: "Ben Kamau" },
  ],
  branches: [],
};
const entry: TimeEntry = {
  id: "t1",
  projectCode: "WEB",
  projectName: "Customer website",
  taskCode: "DESIGN",
  taskName: "Design",
  person: "ann",
  date: today(),
  hours: 7.5,
  description: "First sketches",
  billable: true,
  status: "Draft",
  rejectReason: null,
  invoiceNumber: null,
  canDecide: false,
  cost: null,
  value: null,
};
const hosting: ProjectCost = {
  id: "c1",
  taskCode: "DESIGN",
  date: "2026-12-04",
  type: "Expense",
  description: "Hosting",
  amount: 15000,
  billable: true,
  billAmount: 16500,
  source: "Manual",
  invoiceNumber: null,
};
const billing: ProjectBilling = {
  code: "WEB",
  name: "Customer website",
  customerCode: "C1",
  customerName: "Acme Ltd",
  billing: "TimeAndMaterials",
  status: "Active",
  contractValue: 0,
  taxCode: "V16",
  upTo: today(),
  lines: [{ description: "Design, ann", quantity: 14.5, unitPrice: 3500, amount: 50750 }],
  total: 50750,
  milestones: [],
  invoices: [
    {
      sequence: 1,
      reference: "PRJ-WEB-1",
      kind: "TimeAndMaterials",
      invoiceDate: "2026-11-30",
      upTo: "2026-11-30",
      amount: 1000,
      invoiceNumber: "INV-1",
      invoiceId: "i1",
      posted: true,
      rejected: false,
      canFree: false,
    },
  ],
};
const summary = {
  code: "WEB",
  name: "Customer website",
  manager: "ann",
  billing: "TimeAndMaterials",
  status: "Active",
  customerCode: "C1",
  customerName: "Acme Ltd",
};
const page = {
  [`GET ${prj}/projects/WEB`]: web,
  [`GET ${prj}/choices`]: choices,
  [`GET ${prj}/projects/WEB/costs`]: [
    hosting,
    { ...hosting, id: "c2", description: "Paid", invoiceNumber: "INV-1" },
  ],
};

const button = (name: string | RegExp) => screen.getByRole("button", { name });
/** In a row: the table and the cards for phones both have it. */
const inRow = async (name: string) => (await screen.findAllByRole("button", { name }))[0] as HTMLElement;
const field = (name: RegExp) => screen.getByRole("textbox", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });
const closed = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

beforeEach(() => {
  open.mockReset();
  permissions = [
    "prj.projects.view",
    "prj.projects.manage",
    "prj.time.log",
    "prj.time.approve",
    "prj.costs.manage",
    "prj.billing",
    "fin.ar.view",
  ];
});

it("lists running projects, and finished ones only when asked", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${prj}/projects`]: [
      summary,
      { ...summary, code: "DONE", name: "Done long ago", status: "Closed" },
      { ...summary, code: "BEN", name: "Ben's work", manager: "ben" },
    ],
  });
  show(<ProjectsScreen />);
  await user.click(await screen.findByRole("button", { name: "Customer website" }));
  expect(open).toHaveBeenCalledWith("/projects/WEB");
  expect(screen.queryByRole("button", { name: "Done long ago" })).toBeNull();
  await user.selectOptions(combo(/^Show/), "Managed by me");
  expect(screen.queryByRole("button", { name: "Ben's work" })).toBeNull();
  await user.selectOptions(combo(/^Show/), "Finished");
  expect(button("Done long ago")).toBeVisible();
});

it("asks for customer, price and account only when the project is billed", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${prj}/projects`]: [], [`GET ${prj}/choices`]: choices, [`POST ${prj}/projects`]: fit });
  show(<ProjectsScreen />);
  await user.click(await screen.findByRole("button", { name: "New project" }));
  await user.type(field(/^Name/), " Office fit-out ");
  await user.type(field(/^Code/), "web");
  fireEvent.change(screen.getByLabelText(/^Starts/), { target: { value: "2026-12-01" } });
  await user.selectOptions(combo(/^Billed by/), "Not billed");
  expect(screen.queryByRole("combobox", { name: /^Customer/ })).toBeNull();
  expect(button("Save project")).toBeEnabled();
  await user.selectOptions(combo(/^Billed by/), "Fixed price");
  expect(button("Save project")).toBeDisabled();
  await user.type(field(/^Agreed price/), "900,000");
  await pick(user, combo(/^Customer/), "acme");
  await pick(user, combo(/^Income account/), "4700");
  await user.selectOptions(combo(/^Tax code/), "V16");
  await user.click(button("Save project"));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/projects/WEB"));
  expect(sent(`POST ${prj}/projects`)).toEqual({
    code: "WEB",
    name: "Office fit-out",
    manager: "ann",
    billing: "FixedPrice",
    startDate: "2026-12-01",
    endDate: null,
    customerCode: "C1",
    contractValue: 900000,
    incomeAccountCode: "4700",
    taxCode: "V16",
    branch: null,
  });
});

it("keeps customer and billing once there is an invoice", async () => {
  const user = userEvent.setup();
  answers({ ...page, [`GET ${prj}/projects/WEB`]: { ...web, billed: 1000 } });
  show(<ProjectScreen />);
  await user.click(await screen.findByRole("button", { name: "Edit" }));
  expect(combo(/^Billed by/)).toBeDisabled();
  expect(combo(/^Customer/)).toBeDisabled();
  expect(screen.queryByRole("textbox", { name: /^Code/ })).toBeNull();
});

it("shows the plan against what was used, and changes tasks, team and status", async () => {
  const user = userEvent.setup();
  answers({
    ...page,
    [`PUT ${prj}/projects/WEB/tasks/DESIGN`]: web,
    [`PUT ${prj}/projects/WEB/members`]: web,
    [`POST ${prj}/projects/WEB/status`]: web,
  });
  show(<ProjectScreen />);
  expect((await screen.findAllByText("45 of 40, over"))[0]).toBeVisible();
  await user.click(button("Design"));
  await user.click(screen.getByRole("checkbox", { name: /^Closed/ }));
  await user.click(button("Save task"));
  await closed();
  expect(sent(`PUT ${prj}/projects/WEB/tasks/DESIGN`)).toEqual({
    name: "Design",
    budgetHours: 40,
    budgetCost: 60000,
    closed: true,
  });

  await user.click(screen.getByRole("tab", { name: "Team" }));
  await user.click(button("Add a person"));
  await user.click(combo(/^Person/));
  expect(screen.queryByRole("option", { name: /^Ann/ })).toBeNull(); // already on the team
  await user.keyboard("ben{Enter}");
  await user.type(field(/^Price per hour/), "3,500");
  await user.click(button("Save person"));
  await closed();
  expect(sent(`PUT ${prj}/projects/WEB/members`)).toEqual({
    userName: "ben",
    role: null,
    costRate: 0,
    billRate: 3500,
  });

  await user.click(button("Put on hold"));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Put on hold" }));
  await closed();
  expect(calls()).toContain(`POST ${prj}/projects/WEB/status?status=OnHold`);
});

it("adds a cost to an open task, and deletes only what is not invoiced", async () => {
  const user = userEvent.setup();
  answers({
    ...page,
    [`POST ${prj}/projects/WEB/costs`]: hosting,
    [`DELETE ${prj}/projects/WEB/costs/c1`]: null,
  });
  show(<ProjectScreen />);
  await user.click(await screen.findByRole("tab", { name: "Costs" }));
  await user.click(await screen.findByRole("button", { name: "Add a cost" }));
  const dialog = within(screen.getByRole("dialog"));
  expect(dialog.queryByRole("option", { name: "Old work" })).toBeNull(); // closed
  await user.type(field(/^What for/), "Hosting");
  await user.type(field(/^Amount/), "15,000");
  await user.type(field(/^Mark-up/), "10");
  await user.click(button("Save cost"));
  await closed();
  expect(sent(`POST ${prj}/projects/WEB/costs`)).toEqual({
    taskCode: "DESIGN",
    date: today(),
    type: "Expense",
    description: "Hosting",
    amount: 15000,
    billable: true,
    markupPercent: 10,
  });
  await user.click(await inRow("Delete"));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));
  await closed();
  expect(calls()).toContain(`DELETE ${prj}/projects/WEB/costs/c1`);
});

it("plans milestones up to the agreed price and marks them reached", async () => {
  const user = userEvent.setup();
  answers({
    ...page,
    [`GET ${prj}/projects/WEB`]: fit,
    [`POST ${prj}/projects/WEB/milestones`]: fit,
    [`POST ${prj}/projects/WEB/milestones/m2/reach`]: fit,
  });
  show(<ProjectScreen />);
  await user.click(await screen.findByRole("tab", { name: "Milestones" }));
  await user.click(button("New milestone"));
  expect(field(/^Amount/)).toHaveValue("100000"); // what is left of the price
  await user.type(field(/^Name/), "Snags");
  fireEvent.change(screen.getByLabelText(/^Due/), { target: { value: "2027-02-28" } });
  await user.click(button("Save milestone"));
  await closed();
  expect(sent(`POST ${prj}/projects/WEB/milestones`)).toEqual({
    name: "Snags",
    dueDate: "2027-02-28",
    amount: 100000,
  });
  await user.click(await inRow("Mark reached")); // only the one still to do has it
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Mark reached" }));
  await closed();
  expect(calls()).toContain(`POST ${prj}/projects/WEB/milestones/m2/reach`);
});

it("only shows a project to someone who may not change it", async () => {
  permissions = ["prj.projects.view"];
  answers(page);
  show(<ProjectScreen />);
  expect(await screen.findByRole("tab", { name: "Tasks" })).toBeVisible();
  for (const name of ["Edit", "Put on hold", "New task", "Bill the customer", "Design"])
    expect(screen.queryByRole("button", { name })).toBeNull();
  expect(screen.queryByRole("tab", { name: "Time" })).toBeNull();
});

it("adds hours and sends drafts for approval", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${prj}/time/projects`]: [
      {
        code: "WEB",
        name: "Customer website",
        startDate: "2026-12-01",
        billable: true,
        tasks: [{ code: "DESIGN", name: "Design" }],
        people: ["ann", "ben"],
      },
    ],
    [`GET ${prj}/time`]: [
      { ...entry, id: "t0", status: "Rejected", rejectReason: "Wrong task", hours: 1 },
      { ...entry, id: "t2", status: "Approved", hours: 2 },
      entry,
    ],
    [`POST ${prj}/time`]: entry,
    [`POST ${prj}/time/t1/submit`]: entry,
  });
  show(<MyTimeScreen />);
  expect(await screen.findByText("9.5 hours")).toBeVisible(); // without the rejected one
  expect(screen.getAllByText("Wrong task")[0]).toBeVisible();
  expect(calls().find((c) => c.startsWith(`GET ${prj}/time?`))).toContain("person=ann");
  await user.click(button("Add hours"));
  await user.type(field(/^Hours/), "7.5");
  await user.type(field(/^What was done/), "First sketches");
  await user.click(button("Save hours"));
  await closed();
  expect(sent(`POST ${prj}/time`)).toEqual({
    projectCode: "WEB",
    taskCode: "DESIGN",
    date: today(),
    hours: 7.5,
    description: "First sketches",
    billable: true,
    person: null,
  });
  await user.click(button("Send 1 for approval"));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Send" }));
  await closed();
  expect(calls()).toContain(`POST ${prj}/time/t1/submit`);
  expect(calls()).not.toContain(`POST ${prj}/time/t0/submit`);
});

it("approves the team's hours together, and rejects one with a reason", async () => {
  const user = userEvent.setup();
  const waiting = { ...entry, status: "Submitted", canDecide: true, person: "ben", value: 26250 };
  answers({
    [`GET ${prj}/time`]: [
      waiting,
      { ...waiting, id: "t2", person: "cate", date: addDays(today(), -1) },
      { ...waiting, id: "t3", person: "ann", canDecide: false },
    ],
    [`POST ${prj}/time/t1/approve`]: waiting,
    [`POST ${prj}/time/t2/approve`]: waiting,
    [`POST ${prj}/time/t1/reject`]: waiting,
  });
  show(<TimeApprovalsScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve all 2" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await closed();
  expect(calls().filter((c) => c.endsWith("/approve"))).toHaveLength(2);
  await user.selectOptions(combo(/^Person/), "ben");
  await user.click(await inRow("Reject"));
  await user.type(field(/^Reason/), "Wrong task");
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Reject" }));
  await closed();
  expect(sent(`POST ${prj}/time/t1/reject`)).toEqual({ reason: "Wrong task" });
});

it("lists what is ready to bill", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${prj}/billing`]: [
      { ...summary, billed: 0, unbilled: 50750 },
      { ...summary, code: "NONE", name: "All billed", billed: 100, unbilled: 0 },
    ],
  });
  show(<ProjectBillingListScreen />);
  await user.click(await screen.findByRole("button", { name: "Customer website" }));
  expect(open).toHaveBeenCalledWith("/projects/billing/WEB");
  expect(screen.queryByRole("button", { name: "All billed" })).toBeNull();
  await user.selectOptions(combo(/^Show/), "All billable projects");
  expect(button("All billed")).toBeVisible();
});

it("invoices hours and costs up to the chosen day", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${prj}/billing/WEB`]: (asked: URLSearchParams) => ({ ...billing, upTo: asked.get("upTo") }),
    [`POST ${prj}/projects/WEB/bill`]: { ...billing.invoices[0], invoiceNumber: "INV-2", posted: false },
  });
  show(<ProjectBillingScreen />);
  expect((await screen.findAllByRole("link", { name: "INV-1" }))[0]).toHaveAttribute(
    "href",
    "/ledger/receivables/invoices/i1",
  );
  fireEvent.change(screen.getByLabelText(/^Up to/), { target: { value: "2026-12-10" } });
  await waitFor(() => expect(button("Create invoice")).toBeEnabled());
  await user.click(button("Create invoice"));
  expect(screen.getByRole("dialog", { name: "Invoice Acme Ltd for 50,750.00?" })).toBeVisible();
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Create invoice" }));
  await closed();
  expect(sent(`POST ${prj}/projects/WEB/bill`)).toEqual({ upTo: "2026-12-10" });
});

it("invoices a reached milestone, with only the billing permission", async () => {
  permissions = ["prj.billing"];
  const user = userEvent.setup();
  answers({
    [`GET ${prj}/billing/WEB`]: {
      ...billing,
      billing: "FixedPrice",
      lines: [],
      total: 0,
      milestones: fit.milestones,
    },
    [`POST ${prj}/projects/WEB/milestones/m1/invoice`]: billing.invoices[0],
  });
  show(<ProjectBillingScreen />);
  expect(await screen.findAllByRole("button", { name: "Create invoice" })).toHaveLength(2); // table and cards
  await user.click(await inRow("Create invoice")); // one: only the reached milestone
  expect(screen.queryByRole("link", { name: "INV-1" })).toBeNull(); // may not open receivables
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Create invoice" }));
  await closed();
  expect(calls()).toContain(`POST ${prj}/projects/WEB/milestones/m1/invoice`);
});
