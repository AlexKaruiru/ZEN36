// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Report, ReportResult, ReportRun, Schedule } from "@/lib/api/reports/reports";
import { addDays, today } from "@/lib/format";
import { fakeBackend, show } from "@/test/harness";
import ReportCatalogueScreen from "./catalogue";
import ReportScreen from "./report";
import ReportRunsScreen from "./runs";
import ReportSchedulesScreen from "./schedules";
import { fromKept, sayWhen, type Timetable, toKept } from "./timetable";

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
// The real one is tested in lib/documents; it takes seconds in jsdom.
vi.mock("@/lib/documents/pdf", () => ({
  toPdf: async () => new Blob(["%PDF"]),
  fitsPdf: () => true,
  pdfRowLimit: 3000,
}));
const { answers, calls, sent } = fakeBackend();

const rpt = "/api/v1/rpt";
const profit: Report = {
  code: "fin.profit_and_loss",
  name: "Profit and loss",
  module: "fin",
  permission: "fin.reports.view",
  description: "Income and expenses.",
  parameters: [
    { name: "from", label: "From", type: "Date", required: true },
    { name: "to", label: "To", type: "Date", required: true },
    { name: "branch", label: "Branch", type: "Text", required: false },
  ],
  columns: [
    { key: "name", label: "Name", type: "Text" },
    { key: "on", label: "On", type: "Date" },
    { key: "amount", label: "Amount", type: "Money" },
  ],
};
const vat: Report = {
  ...profit,
  code: "tax.vat_sales",
  name: "VAT sales schedule",
  module: "tax",
  parameters: [
    { name: "year", label: "Year", type: "Number", required: true },
    { name: "month", label: "Month", type: "Number", required: true },
  ],
};
const result: ReportResult = {
  report: profit,
  parameters: { from: "2026-11-01", to: "2026-11-30", branch: null },
  rows: [
    ["Sales", "2026-11-12", 7500],
    ["Rent", null, -500],
  ],
  totals: ["Net profit", null, 7000],
  notes: ["Year-end left out"],
  totalRows: 900,
  truncated: true,
};
const run: ReportRun = {
  id: "r1",
  reportCode: profit.code,
  format: "csv",
  parameters: { from: "2026-11-01", to: "2026-11-30" },
  scheduleId: null,
  requestedBy: "ann",
  status: "Succeeded",
  rowCount: 2,
  error: null,
  fileName: "profit.csv",
  contentType: "text/csv",
  sizeBytes: 10,
  sha256: "x",
  startedAt: "2026-12-01T06:00:00Z",
  finishedAt: "2026-12-01T06:00:01Z",
};
const csv = "\uFEFFName,On,Amount\r\nSales,2026-11-12,7500\r\n'=Rent,,-500.5\r\nNet profit,,6999.5\r\n";
const file = () => new Response(csv);
const schedule: Schedule = {
  id: "s1",
  name: "Monthly VAT",
  reportCode: vat.code,
  format: "csv",
  parameters: { year: "@prevMonthYear", month: "@prevMonth" },
  frequency: "Daily",
  ...(toKept({ frequency: "Daily", time: "06:00", weekday: "Monday", day: 1 }) as { timeOfDayUtc: string }),
  owner: "ann",
  isActive: true,
  nextRunAt: "2027-01-01T03:00:00Z",
  lastRunAt: null,
  lastRunId: null,
};
const button = (name: string | RegExp) => screen.getByRole("button", { name });
const inDialog = (name: string) => within(screen.getByRole("dialog")).getByRole("button", { name });
const combo = (name: RegExp) => screen.getByRole("combobox", { name });
const closed = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
const saved: string[] = [];
/** The open preview, on its spreadsheet side. */
const preview = async (user: ReturnType<typeof userEvent.setup>) => {
  await user.click(await screen.findByRole("tab", { name: "Spreadsheet" }));
  return within(await screen.findByRole("table", { name: "Spreadsheet" }));
};

beforeEach(() => {
  open.mockReset();
  params = { code: profit.code };
  permissions = ["rpt.schedules.manage"];
  saved.length = 0;
  URL.createObjectURL = () => "blob:x";
  URL.revokeObjectURL = () => {};
  HTMLAnchorElement.prototype.click = function (this: HTMLAnchorElement) {
    saved.push(this.download);
  };
});

it("lists the reports by module and opens one", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${rpt}/reports`]: [profit, vat] });
  show(<ReportCatalogueScreen />);
  await user.click(await screen.findByRole("button", { name: "Profit and loss" }));
  expect(open).toHaveBeenCalledWith("/reports/fin.profit_and_loss");
  await user.selectOptions(combo(/^Module/), "Tax");
  expect(screen.queryByRole("button", { name: "Profit and loss" })).toBeNull();
  expect(button("VAT sales schedule")).toBeVisible();
});

it("runs a report and downloads what is on the screen", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${rpt}/reports`]: [profit],
    [`POST ${rpt}/reports/${profit.code}/run`]: result,
    [`POST ${rpt}/reports/${profit.code}/export`]: run,
    [`GET ${rpt}/runs/r1/file`]: file,
  });
  show(<ReportScreen />);
  const from = await screen.findByLabelText(/^From/);
  expect(from).toHaveValue(`${today().slice(0, 7)}-01`);
  expect(screen.getByLabelText(/^To/)).toHaveValue(today());
  fireEvent.change(from, { target: { value: "2026-11-01" } });
  fireEvent.change(screen.getByLabelText(/^To/), { target: { value: "2026-11-30" } });
  await user.click(button("Show report"));
  const table = within(await screen.findByRole("table", { name: "Profit and loss" }));
  expect(table.getByRole("row", { name: "Sales 12 Nov 2026 7,500.00" })).toBeVisible();
  expect(table.getByRole("row", { name: "Rent -500.00" })).toBeVisible();
  expect(sent(`POST ${rpt}/reports/${profit.code}/run`)).toEqual({
    parameters: { from: "2026-11-01", to: "2026-11-30", branch: null },
  });
  expect(screen.getByText("From: 01 Nov 2026, To: 30 Nov 2026 · Rows: 900")).toBeVisible();
  expect(screen.getByText(/Only the first 2 rows/)).toBeVisible();
  expect(screen.getByText("Net profit").nextSibling).toHaveTextContent("7,000.00");
  expect(screen.getByText("Year-end left out")).toBeVisible();

  fireEvent.change(from, { target: { value: "2026-01-01" } }); // not shown yet, so not in the file
  await user.click(button("Preview"));
  const sheet = await preview(user);
  expect(sheet.getByRole("row", { name: "6 Sales 12 Nov 2026 7,500.00" })).toBeVisible();
  expect(sheet.getByRole("row", { name: "7 =Rent -500.50" })).toBeVisible();
  expect(sheet.getByRole("row", { name: "8 Net profit 6,999.50" })).toBeVisible();
  expect(sheet.getByText("Year-end left out")).toBeVisible();
  await user.click(inDialog("Download CSV"));
  await user.click(inDialog("Download PDF"));
  await waitFor(() => expect(saved).toEqual(["profit.csv", "profit.pdf"]));
  await user.click(inDialog("Close"));
  await user.click(button("Preview")); // the same file, not another one
  await preview(user);
  expect(calls().filter((c) => c.endsWith("/export"))).toHaveLength(1);
  expect(sent(`POST ${rpt}/reports/${profit.code}/export`)).toEqual({
    format: "csv",
    parameters: { from: "2026-11-01", to: "2026-11-30", branch: null },
  });
});

it("asks for a year and month in one field, last month first, and shows why a report was refused", async () => {
  params = { code: vat.code };
  const user = userEvent.setup();
  answers({
    [`GET ${rpt}/reports`]: [vat],
    [`POST ${rpt}/reports/${vat.code}/run`]: { status: 422, title: "No", detail: "Too many rows." },
  });
  show(<ReportScreen />);
  await user.click(await screen.findByRole("button", { name: "Show report" }));
  expect(await screen.findByText("Too many rows.")).toBeVisible();
  const last = addDays(`${today().slice(0, 7)}-01`, -1);
  expect(sent(`POST ${rpt}/reports/${vat.code}/run`)).toEqual({
    parameters: { year: last.slice(0, 4), month: String(Number(last.slice(5, 7))) },
  });
});

it("says so when the report is not there for this user", async () => {
  params = { code: "hr.secret" };
  answers({ [`GET ${rpt}/reports`]: [profit] });
  show(<ReportScreen />);
  expect(await screen.findByText("This report is not there.")).toBeVisible();
});

it("previews an earlier run again, but not a failed one", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${rpt}/reports`]: [profit],
    [`GET ${rpt}/runs`]: [
      run,
      { ...run, id: "r2", scheduleId: "s1", status: "Failed", fileName: null, error: "You may not run it." },
    ],
    [`GET ${rpt}/runs/r1/file`]: file,
  });
  show(<ReportRunsScreen />);
  expect((await screen.findAllByText("You may not run it."))[0]).toBeVisible();
  expect((await screen.findAllByText("From: 01 Nov 2026, To: 30 Nov 2026"))[0]).toBeVisible();
  expect(screen.getAllByText("by itself")[0]).toBeVisible();
  await user.click(screen.getAllByRole("button", { name: "Preview" })[1] as HTMLElement); // the first is the list's own
  expect((await preview(user)).getByRole("row", { name: "6 Sales 12 Nov 2026 7,500.00" })).toBeVisible();
  expect(calls()).toContain(`GET ${rpt}/runs/r1/file`);
});

it("schedules a report with days that move along", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${rpt}/reports`]: [profit, vat],
    [`GET ${rpt}/schedules`]: [],
    [`POST ${rpt}/schedules`]: schedule,
  });
  show(<ReportSchedulesScreen />);
  await user.click(await screen.findByRole("button", { name: "New schedule" }));
  expect(button("Save schedule")).toBeDisabled();
  await waitFor(() => expect(combo(/^Report/).querySelectorAll("option")).toHaveLength(3));
  await user.selectOptions(combo(/^Report/), "Profit and loss");
  expect(combo(/^From/)).toHaveDisplayValue("Start of last month");
  await user.selectOptions(combo(/^To/), "Today");
  await user.selectOptions(combo(/^How often/), "Every week");
  await user.selectOptions(combo(/^Day/), "Friday");
  fireEvent.change(screen.getByLabelText(/^Time/), { target: { value: "12:30" } });
  await user.click(button("Save schedule"));
  await closed();
  expect(sent(`POST ${rpt}/schedules`)).toEqual({
    reportCode: profit.code,
    format: "csv",
    name: "Profit and loss",
    parameters: { from: "@prevMonthStart", to: "@today", branch: null },
    ...toKept({ frequency: "Weekly", time: "12:30", weekday: "Friday", day: 1 }),
  });
});

it("changes and switches off a schedule; only its owner may change it", async () => {
  const user = userEvent.setup();
  permissions = ["rpt.schedules.manage", "rpt.runs.view_all"];
  answers({
    [`GET ${rpt}/reports`]: [vat],
    [`GET ${rpt}/schedules`]: [schedule, { ...schedule, id: "s2", name: "Ben's", owner: "ben" }],
    [`PUT ${rpt}/schedules/s1`]: schedule,
    [`POST ${rpt}/schedules/s1/active`]: { ...schedule, isActive: false },
  });
  show(<ReportSchedulesScreen />);
  const table = within(await screen.findByRole("table", { name: "Scheduled reports" }));
  expect(await table.findAllByText("Last month")).toHaveLength(2);
  expect(table.getAllByText("Every day at 06:00")).toHaveLength(2);
  expect(table.getAllByRole("button", { name: "Edit" })).toHaveLength(1);
  await user.click(table.getByRole("button", { name: "Edit" }));
  await user.selectOptions(combo(/^Month/), "This month");
  await user.click(button("Save schedule"));
  await closed();
  expect(sent(`PUT ${rpt}/schedules/s1`)).toMatchObject({
    name: "Monthly VAT",
    parameters: { year: "@year", month: "@month" },
    frequency: "Daily",
  });
  await user.click(table.getAllByRole("button", { name: "Deactivate" })[0] as HTMLElement);
  await user.click(inDialog("Deactivate"));
  await closed();
  expect(sent(`POST ${rpt}/schedules/s1/active`)).toEqual({ isActive: false });
});

it("turns the user's clock into UTC and back, over midnight too", () => {
  const nairobi = -180;
  const at = (t: Partial<Timetable>): Timetable => ({
    frequency: "Weekly",
    time: "01:00",
    weekday: "Monday",
    day: 5,
    ...t,
  });
  expect(toKept(at({}), nairobi)).toEqual({
    frequency: "Weekly",
    timeOfDayUtc: "22:00:00",
    dayOfWeek: "Sunday",
    dayOfMonth: null,
  });
  expect(toKept(at({ frequency: "Monthly" }), nairobi)).toMatchObject({ dayOfWeek: null, dayOfMonth: 4 });
  expect(toKept(at({ frequency: "Monthly", day: 1 }), nairobi)).toBeNull(); // the last day of a month in UTC
  expect(toKept(at({ frequency: "Monthly", day: 1, time: "03:00" }), nairobi)).toMatchObject({
    dayOfMonth: 1,
  });
  const back = fromKept(
    { frequency: "Weekly", timeOfDayUtc: "22:00:00", dayOfWeek: "Sunday", dayOfMonth: null },
    nairobi,
  );
  expect(sayWhen(back)).toBe("Every Monday at 01:00");
});
