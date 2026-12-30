// @vitest-environment jsdom
import { cleanup, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { StaffContract, Suspension } from "@/lib/api/hr/contracts";
import type { Employee } from "@/lib/api/hr/payroll";
import { addDays, today } from "@/lib/format";
import { fakeBackend, show } from "@/test/harness";
import StaffContractsScreen from "./contracts";
import EmployeeScreen from "./employee";
import SuspensionScreen from "./suspension";
import SuspensionsScreen from "./suspensions";

const open = vi.fn();
const setTitle = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "s1", code: "E1" }, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, sent } = fakeBackend();
const hr = "/api/v1/hr";
const person: Employee = {
  id: "e1",
  code: "E1",
  name: "Achieng Otieno",
  department: "Shop",
  jobTitle: "Cashier",
  hireDate: "2025-01-01",
  exitDate: null,
  basicSalary: 21000,
  hasGivenNotice: false,
  previousCode: null,
  taxNumbers: { kraPin: null, idNumber: null, nssfNumber: null, shaNumber: null },
  payItems: [],
};
const contract: StaffContract = {
  id: "c1",
  number: "CON-000001",
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  kind: "FixedTerm",
  startsOn: "2025-01-01",
  endsOn: "2025-12-31",
  lastDay: "2025-12-31",
  probationEndsOn: "2025-06-30",
  confirmedOn: null,
  confirmedBy: null,
  note: null,
  state: "Ended",
  isLatest: true,
  stillHere: true,
  createdBy: "ann",
  cancelledAt: null,
  cancelledBy: null,
  cancelReason: null,
  files: [],
};
const paper = {
  id: "f1",
  name: "Fixed term, shop staff",
  fileName: "shop.docx",
  sizeBytes: 2048,
  addedBy: "ann",
  addedAt: "2026-12-30T08:00:00Z",
};
const list = { contracts: [contract], without: [], remindDays: 30, mostProbationMonths: 12 };
const suspension: Suspension = {
  id: "s1",
  number: "SUS-000001",
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  fromDate: "2026-11-16",
  expectedUntil: "2026-12-04",
  endedOn: null,
  payPercent: 50,
  closeSignIn: true,
  reason: "Cash missing",
  state: "Running",
  outcome: null,
  endNote: null,
  months: [{ period: "2026-11-01", runNumber: "PAY-000001", days: 5.5, withheld: 5500, counted: true }],
  createdBy: "ann",
  endedAt: null,
  endedBy: null,
  cancelledAt: null,
  cancelledBy: null,
  cancelReason: null,
};
const staff = (e: Employee, ...others: Employee[]) => ({
  [`GET ${hr}/employees`]: [e, ...others],
  [`GET ${hr}/employees/E1`]: e,
  [`GET ${hr}/contracts`]: list,
  [`GET ${hr}/contract-templates`]: [],
  [`GET ${hr}/leaving/setup`]: { holdPay: false, checks: [] },
});

beforeEach(() => {
  permissions = ["hr.employees.view", "hr.employees.edit", "hr.leaving.view", "hr.leaving.manage"];
  open.mockReset();
});

it("lists whose contract is running, ending, over, and who has none", async () => {
  const soon = {
    ...contract,
    id: "c2",
    number: "CON-000002",
    employeeName: "Brian Mwangi",
    state: "Running" as const,
  };
  const ending = { ...soon, endsOn: addDays(today(), 10), stillHere: false, confirmedOn: "2025-06-30" };
  answers({
    [`GET ${hr}/contracts`]: {
      ...list,
      contracts: [contract, ending],
      without: [{ employeeCode: "E3", employeeName: "Carol Njeri", hireDate: "2025-01-01" }],
    },
  });
  const user = userEvent.setup();
  show(<StaffContractsScreen />);
  expect((await screen.findAllByText("Brian Mwangi")).length).toBeGreaterThan(0);
  expect(screen.queryByText("Achieng Otieno")).toBeNull();
  await user.selectOptions(screen.getByRole("combobox", { name: "Show" }), "ending");
  expect(screen.getAllByText("Brian Mwangi").length).toBeGreaterThan(0);
  await user.selectOptions(screen.getByRole("combobox", { name: "Show" }), "over");
  expect(screen.queryByText("Brian Mwangi")).toBeNull();
  await user.click(screen.getAllByText("Achieng Otieno")[0] as HTMLElement);
  expect(open).toHaveBeenCalledWith("/hr/employees/E1");
  await user.click(screen.getByRole("tab", { name: "Without a contract (1)" }));
  expect((await screen.findAllByText("Carol Njeri")).length).toBeGreaterThan(0);
});

it("renews a contract that ended from the day after, or lets the person go", async () => {
  answers({ ...staff(person), [`POST ${hr}/contracts`]: contract });
  const user = userEvent.setup();
  show(<EmployeeScreen />);
  await user.click(await screen.findByRole("button", { name: "Renew or new terms" }));
  let dialog = await screen.findByRole("dialog");
  const save = within(dialog).getByRole("button", { name: "Save contract" });
  expect(save).toBeDisabled(); // a fixed term needs its last day
  await user.selectOptions(within(dialog).getByRole("combobox"), "Permanent");
  await user.click(save);
  await waitFor(() =>
    expect(sent(`POST ${hr}/contracts`)).toEqual({
      employeeCode: "E1",
      kind: "Permanent",
      startsOn: "2026-01-01",
      endsOn: null,
      probationEndsOn: null,
      note: null,
    }),
  );
  await user.click(await screen.findByRole("button", { name: "Enter leaving" }));
  dialog = await screen.findByRole("dialog");
  expect(within(dialog).getByLabelText(/Last day/)).toHaveValue("2025-12-31");
  expect(within(dialog).getByDisplayValue("Contract ended")).toBeInTheDocument();
});

it("confirms a probation, and only shows contracts to who may not edit", async () => {
  answers({ ...staff(person), [`POST ${hr}/contracts/c1/confirm`]: contract });
  const user = userEvent.setup();
  const { unmount } = show(<EmployeeScreen />);
  await user.click(await screen.findByRole("button", { name: "Probation passed" }));
  await user.click(
    within(await screen.findByRole("dialog")).getByRole("button", { name: "Probation passed" }),
  );
  await waitFor(() => expect(sent(`POST ${hr}/contracts/c1/confirm`)).toEqual({ confirmedOn: "2025-06-30" }));
  unmount();
  permissions = ["hr.employees.view"];
  show(<EmployeeScreen />);
  expect((await screen.findAllByText("CON-000001")).length).toBeGreaterThan(0);
  expect(screen.queryByRole("button", { name: "Renew or new terms" })).toBeNull();
});

it("hires somebody again under a new number, once", async () => {
  const left = { ...person, exitDate: "2026-10-31" };
  answers({
    ...staff(left),
    [`POST ${hr}/employees/E1/rehire`]: { ...person, code: "E9", previousCode: "E1" },
  });
  const user = userEvent.setup();
  const { unmount } = show(<EmployeeScreen />);
  await user.click(await screen.findByRole("button", { name: "Hire again" }));
  const dialog = await screen.findByRole("dialog");
  await user.type(within(dialog).getByLabelText(/New staff number/), "e9");
  await user.click(within(dialog).getByRole("button", { name: "Hire again" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/employees/E1/rehire`)).toEqual({
      code: "E9",
      hireDate: today(),
      department: "Shop",
      jobTitle: "Cashier",
      basicSalary: 21000,
    }),
  );
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/employees/E9"));
  unmount();
  answers(staff(left, { ...person, id: "e9", code: "E9", previousCode: "E1" }));
  show(<EmployeeScreen />);
  expect(await screen.findByRole("link", { name: "E9" })).toHaveAttribute("href", "/hr/employees/E9");
  expect(screen.queryByRole("button", { name: "Hire again" })).toBeNull();
});

it("suspends somebody on half pay", async () => {
  answers({
    [`GET ${hr}/suspensions`]: [],
    [`GET ${hr}/employees`]: [person],
    [`POST ${hr}/suspensions`]: suspension,
  });
  const user = userEvent.setup();
  show(<SuspensionsScreen />);
  await user.click(await screen.findByRole("button", { name: "Suspend somebody" }));
  const dialog = await screen.findByRole("dialog");
  await user.click(within(dialog).getByRole("combobox", { name: /Employee/ }));
  await user.click(await screen.findByRole("option", { name: /Achieng/ }));
  await user.clear(within(dialog).getByLabelText(/Part of the pay/));
  await user.type(within(dialog).getByLabelText(/Part of the pay/), "50");
  await user.click(within(dialog).getByLabelText("They cannot sign in while it lasts"));
  await user.type(within(dialog).getByLabelText(/Reason/), "Cash missing");
  await user.click(within(dialog).getByRole("button", { name: "Suspend" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/suspensions`)).toEqual({
      employeeCode: "E1",
      fromDate: today(),
      expectedUntil: null,
      payPercent: 50,
      closeSignIn: true,
      reason: "Cash missing",
    }),
  );
  await waitFor(() => expect(open).toHaveBeenCalledWith("/hr/suspensions/s1"));
});

it("ends a suspension; the pay kept back stays in view, and its part cannot change once paid", async () => {
  answers({
    ...staff(person),
    [`GET ${hr}/suspensions/s1`]: suspension,
    [`POST ${hr}/suspensions/s1/end`]: suspension,
  });
  const user = userEvent.setup();
  show(<SuspensionScreen />);
  expect((await screen.findAllByText("5,500.00")).length).toBeGreaterThan(0);
  await user.click(screen.getByRole("button", { name: "Edit" }));
  expect(within(await screen.findByRole("dialog")).getByLabelText(/Part of the pay/)).toBeDisabled();
  await user.keyboard("{Escape}");
  await user.click(screen.getByRole("button", { name: "End suspension" }));
  const dialog = await screen.findByRole("dialog");
  await user.selectOptions(within(dialog).getByRole("combobox"), "Warned");
  await user.click(within(dialog).getByRole("button", { name: "End suspension" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/suspensions/s1/end`)).toEqual({
      endedOn: today(),
      outcome: "Warned",
      note: null,
    }),
  );
});

it("leads from a dismissal to the leaving", async () => {
  const over = {
    ...suspension,
    state: "Ended" as const,
    outcome: "Dismissed" as const,
    endedOn: "2026-12-04",
  };
  answers({ ...staff(person), [`GET ${hr}/suspensions/s1`]: over });
  const user = userEvent.setup();
  show(<SuspensionScreen />);
  await user.click(await screen.findByRole("button", { name: "Enter leaving" }));
  const dialog = await screen.findByRole("dialog");
  expect(within(dialog).getByDisplayValue("Dismissed")).toBeInTheDocument();
  expect(within(dialog).getByLabelText(/Last day/)).toHaveValue("2026-12-04");
  expect(screen.queryByRole("button", { name: "End suspension" })).toBeNull();
});

it("keeps the templates of the company", async () => {
  answers({
    ...staff(person),
    [`GET ${hr}/contract-templates`]: [paper],
    [`POST ${hr}/contract-templates`]: paper,
    [`DELETE ${hr}/contract-files/f1`]: null,
  });
  const user = userEvent.setup();
  show(<StaffContractsScreen />);
  await user.click(await screen.findByRole("tab", { name: "Templates (1)" }));
  expect(await screen.findByText("Fixed term, shop staff")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Add template" }));
  const dialog = await screen.findByRole("dialog");
  const add = within(dialog).getByRole("button", { name: "Add template" });
  await user.type(within(dialog).getByRole("textbox", { name: /Name/ }), "Casual");
  expect(add).toBeDisabled(); // no file yet
  const file = new File(["%PDF"], "casual.pdf", { type: "application/pdf" });
  await user.upload(dialog.querySelector("input[type=file]") as HTMLInputElement, file);
  await user.click(add);
  await waitFor(() => expect(sent(`POST ${hr}/contract-templates`)).toMatchObject({ name: "Casual" }));
  await user.click(await screen.findByRole("button", { name: "Remove shop.docx" }));
  await user.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(sent(`DELETE ${hr}/contract-files/f1`)).toEqual({}));
});

it("keeps the signed copy with its contract, and shows which have none", async () => {
  const signed = { ...contract, files: [{ ...paper, name: null, fileName: "signed.pdf" }] };
  answers({
    ...staff(person),
    [`GET ${hr}/contracts`]: { ...list, contracts: [signed] },
    [`POST ${hr}/contracts/c1/files`]: paper,
  });
  const user = userEvent.setup();
  show(<EmployeeScreen />);
  expect(await screen.findByText("CON-000001: signed.pdf")).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Add signed copy" }));
  const dialog = await screen.findByRole("dialog");
  const file = new File(["%PDF"], "stamped.pdf", { type: "application/pdf" });
  await user.upload(dialog.querySelector("input[type=file]") as HTMLInputElement, file);
  await user.click(within(dialog).getByRole("button", { name: "Add signed copy" }));
  await waitFor(() => expect(sent(`POST ${hr}/contracts/c1/files`).file).toBeInstanceOf(File));

  permissions = ["hr.employees.view"];
  const running = { ...contract, state: "Running", stillHere: false } as const;
  answers({
    ...staff(person),
    [`GET ${hr}/contracts`]: {
      ...list,
      contracts: [
        { ...running, id: "c2", employeeName: "Brian Mwangi" },
        { ...running, files: signed.files },
      ],
    },
  });
  cleanup();
  show(<StaffContractsScreen />);
  await user.selectOptions(await screen.findByRole("combobox", { name: "Show" }), "unsigned");
  expect(screen.getAllByText("Brian Mwangi").length).toBeGreaterThan(0);
  expect(screen.queryByText("Achieng Otieno")).toBeNull();
});
