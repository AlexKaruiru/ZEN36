// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import { fakeBackend, show } from "@/test/harness";
import JournalScreen from "./journal";
import JournalsScreen from "./journals";
import PeriodsScreen, { nextPeriod } from "./periods";

const open = vi.fn();
const setTitle = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open }),
  useScreenTab: () => ({ params: { id: "j6" }, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));

const { answers, calls } = fakeBackend();
beforeEach(() => {
  permissions = [];
  open.mockReset();
});

const accounts = [
  { id: "a1", code: "1010", name: "Bank", type: "Asset", isActive: true },
  { id: "a2", code: "1020", name: "Old till", type: "Asset", isActive: false },
];
const summary = (number: number) => ({
  id: `j${number}`,
  number,
  entryDate: "2026-12-01",
  description: `Entry ${number}`,
  status: "Posted",
  total: 100,
  sourceModule: "hr",
  postedBy: "ann",
  postedAt: "2026-12-01T08:00:00Z",
});

it("lists journals in parts, filters on the server and opens one", async () => {
  const user = userEvent.setup();
  answers({
    "GET /api/v1/ledger/accounts": accounts,
    "GET /api/v1/ledger/journals": (q: URLSearchParams) =>
      q.get("search")
        ? [summary(7)]
        : q.get("before")
          ? [summary(1)]
          : Array.from({ length: 50 }, (_, i) => summary(51 - i)),
  });
  show(<JournalsScreen />);
  const table = await screen.findByRole("table");
  const rows = () => table.querySelectorAll("tbody tr").length; // asking 50 rows for their role is slow here
  expect(rows()).toBe(50);
  expect(within(table).getAllByText("HR and payroll")).toHaveLength(50);
  expect(screen.queryByText("Post a journal")).toBeNull();

  await user.click(screen.getByText("Show more"));
  await waitFor(() => expect(rows()).toBe(51));
  expect(calls().at(-1)).toContain("before=2&take=50");
  expect(screen.queryByText("Show more")).toBeNull();

  await user.type(screen.getByLabelText("Search: Journals"), "rent 7");
  await waitFor(() => expect(rows()).toBe(1));
  expect(calls().filter((c) => c.includes("search="))).toEqual([
    "GET /api/v1/ledger/journals?search=rent+7&take=50", // one request, not one per key
  ]);
  await user.click(within(table).getByRole("button", { name: "7" }));
  expect(open).toHaveBeenCalledWith("/ledger/journals/j7");
  await user.click(screen.getByRole("button", { name: "Clear filters" }));
  expect(screen.getByLabelText("Search: Journals")).toHaveValue("");
});

const entry = {
  ...summary(6),
  totalDebit: 100,
  totalCredit: 100,
  lines: [
    { accountId: "a1", accountCode: "1010", debit: 100, credit: 0 },
    { accountId: "a2", accountCode: "1020", debit: 0, credit: 100, memo: "till" },
  ],
};

it("shows a journal and reverses it; a refusal stays in the dialog with what was typed", async () => {
  const user = userEvent.setup();
  permissions = ["fin.journals.reverse"];
  let refuse = true;
  answers({
    "GET /api/v1/ledger/accounts": accounts,
    "GET /api/v1/ledger/journals/j6": entry,
    "POST /api/v1/ledger/journals/j6/reverse": () =>
      refuse
        ? { status: 422, code: "ledger.period_closed", detail: "Period 2026-12 is closed." }
        : { ...entry, id: "j8", number: 8 },
  });
  show(<JournalScreen />);
  const table = await screen.findByRole("table");
  await waitFor(() => expect(within(table).getByText("1020 Old till")).toBeVisible());
  expect(setTitle).toHaveBeenCalledWith("Journal 6");

  await user.click(screen.getByRole("button", { name: "Reverse journal" }));
  const dialog = await screen.findByRole("dialog");
  expect(dialog).toHaveTextContent("This journal came from HR and payroll");
  await user.type(within(dialog).getByLabelText("Description"), "Wrong bank");
  await user.click(within(dialog).getByRole("button", { name: "Reverse journal" }));
  expect(await within(dialog).findByText("Period 2026-12 is closed.")).toBeVisible();
  expect(within(dialog).getByLabelText("Description")).toHaveValue("Wrong bank");

  refuse = false;
  await user.click(within(dialog).getByRole("button", { name: "Reverse journal" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/ledger/journals/j8"));
  expect(screen.queryByRole("dialog")).toBeNull();
  expect(calls().filter((c) => c === "GET /api/v1/ledger/journals/j6").length).toBeGreaterThan(1); // reloaded: now Reversed
});

it("offers no reversal without the permission", async () => {
  answers({ "GET /api/v1/ledger/accounts": accounts, "GET /api/v1/ledger/journals/j6": entry });
  show(<JournalScreen />);
  await screen.findByRole("table");
  expect(screen.queryByRole("button", { name: "Reverse journal" })).toBeNull();
});

const period = (code: string, status: string, startDate: string, endDate: string) => ({
  id: code,
  code,
  status,
  startDate,
  endDate,
});

it("suggests the month after the last period", () => {
  expect(nextPeriod([], "2026-02-17")).toEqual({
    code: "2026-02",
    startDate: "2026-02-01",
    endDate: "2026-02-28",
  });
  const all = [
    period("2026-12", "Open", "2026-12-01", "2026-12-31"),
    period("2026-11", "Closed", "2026-11-01", "2026-11-30"),
  ];
  expect(nextPeriod(all as never)).toEqual({
    code: "2027-01",
    startDate: "2027-01-01",
    endDate: "2027-01-31",
  });
});

it("closes, reopens and adds periods, each only with its permission", async () => {
  const user = userEvent.setup();
  const rows = [
    period("2026-11", "Closed", "2026-11-01", "2026-11-30"),
    period("2026-12", "Open", "2026-12-01", "2026-12-31"),
  ];
  answers({
    "GET /api/v1/ledger/periods": rows,
    "POST /api/v1/ledger/periods/2026-12/close": { ...rows[1], status: "Closed" },
    "POST /api/v1/ledger/periods": period("2027-01", "Open", "2027-01-01", "2027-01-31"),
  });
  const { unmount } = show(<PeriodsScreen />);
  await screen.findByRole("table");
  expect(screen.queryByRole("button", { name: /Close period|New period/ })).toBeNull();
  unmount();

  permissions = ["fin.setup.edit", "fin.periods.close"];
  show(<PeriodsScreen />);
  const table = await screen.findByRole("table");
  expect(within(table).getByRole("button", { name: "Reopen period 2026-11" })).toBeVisible();
  await user.click(within(table).getByRole("button", { name: "Close period 2026-12" }));
  const dialog = await screen.findByRole("dialog");
  // The other "Close" is the dialog's own X.
  const buttons = within(dialog).getAllByRole("button", { name: "Close" });
  await user.click(buttons.find((b) => b.getAttribute("type") === "submit") as HTMLElement);
  await waitFor(() => expect(calls()).toContain("POST /api/v1/ledger/periods/2026-12/close"));

  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  await user.click(screen.getByRole("button", { name: "New period" }));
  expect(await screen.findByLabelText(/Period/)).toHaveValue("2027-01");
  await user.click(screen.getByRole("button", { name: "Create period" }));
  await waitFor(() => expect(calls()).toContain("POST /api/v1/ledger/periods"));
});
