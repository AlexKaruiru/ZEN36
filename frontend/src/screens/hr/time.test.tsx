// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { AttendanceDay, AttendanceOne, MyAttendance } from "@/lib/api/hr/attendance";
import type { LeaveRequest, LeaveType, LeaveYear } from "@/lib/api/hr/leave";
import { today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import AttendanceScreen from "./attendance";
import AttendanceDayScreen from "./attendance-day";
import ClockScreen, { scanAddress } from "./clock-screen";
import LeaveBalanceScreen from "./leave-balance";
import LeaveBalancesScreen from "./leave-balances";
import LeaveRequestScreen from "./leave-request";
import LeaveRequestsScreen, { aroundNow, awayRows } from "./leave-requests";
import MyAttendanceScreen from "./my-attendance";
import MyLeaveScreen from "./my-leave";
import TimeSetupScreen from "./time-setup";

const open = vi.fn();
let permissions: string[] = [];
let params: Record<string, string> = {};
let search = "";
const setTitle = vi.fn();
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params, setTitle, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
vi.mock("next/navigation", () => ({ useSearchParams: () => new URLSearchParams(search) }));
const { answers, calls, sent } = fakeBackend();
const where = vi.fn();

const hr = "/api/v1/hr";
const annual: LeaveType = {
  code: "AL",
  name: "Annual leave",
  daysPerYear: 21,
  isPaid: true,
  countsAllDays: false,
  carryOverDays: 5,
  isActive: true,
};
const leave: LeaveRequest = {
  id: "l1",
  number: "LV-000001",
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  typeName: "Annual leave",
  from: "2026-12-30",
  to: "2027-01-04",
  portion: 1,
  startTime: null,
  days: 3,
  reason: "Family",
  status: "Pending",
  createdBy: "otieno",
  verifiedBy: null,
  verifiedAt: null,
  verifierRemarks: null,
  cancelledAt: null,
  cancelledBy: null,
  cancelReason: null,
};
const year: LeaveYear = {
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  year: 2026,
  balances: [
    {
      typeCode: "AL",
      typeName: "Annual leave",
      countsAllDays: false,
      entitled: 21,
      adjusted: 2.5,
      taken: 4,
      waiting: 0.5,
      left: 19,
    },
    {
      typeCode: "UL",
      typeName: "Unpaid leave",
      countsAllDays: false,
      entitled: null,
      adjusted: 0,
      taken: 0,
      waiting: 0,
      left: null,
    },
  ],
  adjustments: [
    {
      typeName: "Annual leave",
      days: 2.5,
      isCarryOver: true,
      reason: "Carry-over",
      by: "ann",
      at: "2026-01-02T08:00:00Z",
    },
  ],
  requests: [leave],
};
const dayOf = (day: string, part: Partial<AttendanceDay> = {}): AttendanceDay => ({
  day,
  status: "Present",
  firstIn: null,
  lastOut: null,
  hours: 0,
  leaveDays: 0,
  missingOut: false,
  methods: [],
  mark: null,
  note: null,
  ...part,
});
const mine: MyAttendance = {
  employeeCode: "E1",
  employeeName: "Achieng Otieno",
  clockedIn: false,
  since: null,
  methods: ["Scan", "AtPlace", "Remote", "App"],
  days: [dayOf(today())],
};
const clocked = { employeeName: "Achieng Otieno", direction: "In", at: "2026-12-29T05:00:00Z" };

beforeEach(() => {
  open.mockReset();
  permissions = [];
  params = {};
  search = "";
  where.mockReset();
  where.mockImplementation((ok) => ok({ coords: { latitude: -1.2864, longitude: 36.8172, accuracy: 12.4 } }));
  vi.stubGlobal("navigator", Object.assign(window.navigator, {}));
  Object.defineProperty(window.navigator, "geolocation", {
    configurable: true,
    value: { getCurrentPosition: where },
  });
});

it("asks for half a day and shows first what it takes", async () => {
  const user = userEvent.setup();
  answers({
    [`GET ${hr}/leave/mine`]: year,
    [`GET ${hr}/leave/types`]: [annual, { ...annual, code: "OLD", name: "Old leave", isActive: false }],
    [`GET ${hr}/leave/days`]: (q: URLSearchParams) => ({ days: Number(q.get("portion")), holidays: [] }),
    [`POST ${hr}/leave/mine`]: { ...leave, from: "2030-01-04", to: "2030-01-04" },
  });
  show(<MyLeaveScreen />);
  const balances = await screen.findByRole("table", { name: "Days left" });
  expect(within(balances).getByRole("row", { name: /Annual leave 21 2\.5 4 0\.5 19/ })).toBeInTheDocument();
  expect(within(balances).getAllByText("No limit")).toHaveLength(2);
  expect(screen.getByText("Carried over from the year before")).toBeInTheDocument();

  await user.click(screen.getByRole("button", { name: "Ask for leave" }));
  const dialog = await screen.findByRole("dialog");
  await within(dialog).findByRole("option", { name: "Annual leave" });
  expect(within(dialog).queryByRole("option", { name: "Old leave" })).toBeNull();
  await user.selectOptions(within(dialog).getByLabelText(/Kind of leave/), "AL");
  fireEvent.change(within(dialog).getByLabelText(/First day/), { target: { value: "2026-12-30" } });
  expect(within(dialog).getByLabelText(/Last day/)).toHaveValue("2026-12-30");
  await user.selectOptions(within(dialog).getByLabelText("How much of the day"), "Half a day");
  fireEvent.change(within(dialog).getByLabelText("Away from (time)"), { target: { value: "13:00" } });
  expect(await within(dialog).findByText("This takes 0.5 days.")).toBeInTheDocument();
  await user.click(within(dialog).getByRole("button", { name: "Ask for leave" }));
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  expect(sent(`POST ${hr}/leave/mine`)).toEqual({
    typeCode: "AL",
    from: "2026-12-30",
    to: "2026-12-30",
    portion: 0.5,
    startTime: "13:00:00",
    reason: null,
  });
  // The page goes to the year of the new leave.
  await waitFor(() => expect(calls().some((c) => c.includes("leave/mine?year=2030"))).toBe(true));
});

it("says what to do while the user is not linked to an employee", async () => {
  answers({ [`GET ${hr}/leave/mine`]: { status: 422, code: "hr.not_linked", title: "x" } });
  show(<MyLeaveScreen />);
  expect(await screen.findByText("Your user is not linked to an employee yet")).toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Ask for leave" })).toBeDisabled();
});

it("enters leave for somebody and shows who is away", async () => {
  const user = userEvent.setup();
  permissions = ["hr.leave.manage", "hr.leave.view"];
  answers({
    [`GET ${hr}/leave/requests`]: [leave],
    [`GET ${hr}/leave/types`]: [annual],
    [`GET ${hr}/employees`]: [{ code: "E1", name: "Achieng Otieno", exitDate: null }],
    [`GET ${hr}/leave/days`]: {
      days: 3,
      holidays: [{ date: "2027-01-01", name: "New Year", everyYear: true }],
    },
    [`POST ${hr}/leave/requests`]: leave,
  });
  show(<LeaveRequestsScreen />);
  await user.click(await screen.findByRole("button", { name: "LV-000001" }));
  expect(open).toHaveBeenCalledWith("/hr/leave/l1");
  await user.click(screen.getByRole("button", { name: "Enter leave for somebody" }));
  const dialog = await screen.findByRole("dialog");
  await pick(user, within(dialog).getByRole("combobox", { name: /Employee/ }), "Achi");
  await user.selectOptions(within(dialog).getByLabelText(/Kind of leave/), "AL");
  fireEvent.change(within(dialog).getByLabelText(/First day/), { target: { value: "2026-12-30" } });
  fireEvent.change(within(dialog).getByLabelText(/Last day/), { target: { value: "2027-01-04" } });
  expect(await within(dialog).findByText("Not counted: New Year, 01 Jan 2027.")).toBeInTheDocument();
  await user.click(within(dialog).getByRole("button", { name: "Enter leave for somebody" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/leave/requests`)).toMatchObject({ employeeCode: "E1", portion: 1 }),
  );

  const [row] = awayRows(
    [leave, { ...leave, id: "l2", status: "Rejected", from: "2026-12-01" }],
    "2026-12-01",
  );
  expect(Object.keys(row?.cells ?? {})).toEqual(["2026-12-30", "2026-12-31"]);
  expect(awayRows([{ ...leave, portion: 0.5 }], "2027-01-01")[0]?.cells["2027-01-01"]).toMatchObject({
    text: "½",
    tone: "warning",
  });
});

it("lists leave of the months around today, never more days than the API gives", () => {
  expect(aroundNow("2026-12-29")).toEqual({ from: "2026-09-01", to: "2027-08-31" });
  for (let d = 0; d < 366; d++) {
    const now = new Date(Date.UTC(2027, 6, 1 + d)).toISOString().slice(0, 10);
    const { from, to } = aroundNow(now);
    expect((Date.parse(to) - Date.parse(from)) / 86_400_000).toBeLessThanOrEqual(400);
  }
});

it("approves leave, or cancels it", async () => {
  const user = userEvent.setup();
  params = { id: "l1" };
  permissions = ["hr.leave.view", "hr.leave.approve"];
  answers({
    [`GET ${hr}/leave/requests/l1`]: leave,
    [`POST ${hr}/leave/requests/l1/approve`]: { ...leave, status: "Approved" },
    [`POST ${hr}/leave/requests/l1/cancel`]: leave,
  });
  const { unmount } = show(<LeaveRequestScreen />);
  await user.click(await screen.findByRole("button", { name: "Approve" }));
  expect(screen.getByText("They are away then, and it takes 3 days.")).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Cancel leave" })).toBeNull();
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Approve" }));
  await waitFor(() => expect(calls()).toContain(`POST ${hr}/leave/requests/l1/approve`));
  unmount();

  permissions = ["hr.leave.view", "hr.leave.manage"];
  show(<LeaveRequestScreen />);
  await user.click(await screen.findByRole("button", { name: "Cancel leave" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Cancel leave" }));
  await waitFor(() => expect(sent(`POST ${hr}/leave/requests/l1/cancel`)).toEqual({ reason: null }));
});

it("shows days left, carries over and changes days by hand", async () => {
  const user = userEvent.setup();
  permissions = ["hr.leave.manage"];
  const now = Number(today().slice(0, 4));
  answers({
    [`GET ${hr}/leave/balances`]: [
      { employeeCode: "E1", employeeName: "Achieng Otieno", department: null, balances: year.balances },
    ],
    [`POST ${hr}/leave/carry-over/${now}`]: { employees: 1, days: 5 },
    [`GET ${hr}/leave/balances/E1`]: year,
    [`POST ${hr}/leave/adjustments`]: year,
  });
  const { unmount } = show(<LeaveBalancesScreen />);
  expect(await screen.findByRole("columnheader", { name: /Annual leave/ })).toBeInTheDocument();
  expect(screen.queryByRole("columnheader", { name: /Unpaid/ })).toBeNull(); // nothing to be left of
  await user.click(screen.getByRole("button", { name: "Carry over" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Carry over" }));
  await waitFor(() => expect(calls()).toContain(`POST ${hr}/leave/carry-over/${now}`));
  unmount();

  params = { code: "E1" };
  show(<LeaveBalanceScreen />);
  await user.click(await screen.findByRole("button", { name: "Change days" }));
  await user.type(screen.getByRole("spinbutton", { name: /Days/ }), "-1.5");
  await user.type(screen.getByLabelText(/Reason/), "Counted twice");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/leave/adjustments`)).toEqual({
      employeeCode: "E1",
      typeCode: "AL",
      year: 2026,
      days: -1.5,
      reason: "Counted twice",
    }),
  );
});

it("clocks in with the location, taken only on pressing", async () => {
  const user = userEvent.setup();
  answers({ [`GET ${hr}/attendance/mine`]: mine, [`POST ${hr}/attendance/mine`]: clocked });
  show(<MyAttendanceScreen />);
  const button = await screen.findByRole("button", { name: "Clock in" });
  expect(screen.getByRole("button", { name: "Clock out" })).toBeDisabled();
  expect(where).not.toHaveBeenCalled();
  await user.click(button);
  await waitFor(() =>
    expect(sent(`POST ${hr}/attendance/mine`)).toEqual({
      direction: "In",
      note: null,
      latitude: -1.2864,
      longitude: 36.8172,
      accuracyMeters: 12,
    }),
  );
  await user.click(screen.getByRole("radio", { name: "Without location" }));
  await user.click(screen.getByRole("button", { name: "Clock in" }));
  await waitFor(() => expect(sent(`POST ${hr}/attendance/mine`)).toEqual({ direction: "In", note: null }));
  expect(where).toHaveBeenCalledTimes(1);
});

it("says why there is no location, and sends nothing", async () => {
  const user = userEvent.setup();
  where.mockImplementation((_ok, failed) => failed({ code: 1 }));
  answers({ [`GET ${hr}/attendance/mine`]: mine });
  show(<MyAttendanceScreen />);
  await user.click(await screen.findByRole("button", { name: "Clock in" }));
  expect(await screen.findByText(/The browser may not use your location/)).toBeInTheDocument();
});

it("takes the scanned code from the address, with the location only where the place wants it", async () => {
  const user = userEvent.setup();
  search = new URL(scanAddress("http://x", "HQ 1", "ABCD2345")).search;
  answers({
    [`GET ${hr}/attendance/mine`]: mine,
    [`POST ${hr}/attendance/mine`]: (_: unknown, body: { latitude?: number }) =>
      body.latitude ? clocked : { status: 400, code: "hr.location_needed", title: "x" },
  });
  show(<MyAttendanceScreen />);
  expect(await screen.findByText("Code of HQ 1 scanned. Now clock in or out.")).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Clock in" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/attendance/mine`)).toMatchObject({
      placeCode: "HQ 1",
      code: "ABCD2345",
      latitude: -1.2864,
    }),
  );
});

it("sends those without a way in the app to the reader", async () => {
  answers({ [`GET ${hr}/attendance/mine`]: { ...mine, methods: [] } });
  show(<MyAttendanceScreen />);
  expect(await screen.findByText(/You clock in on the reader/)).toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Clock in" })).toBeNull();
});

it("shows everybody's day and month", async () => {
  const user = userEvent.setup();
  const late = dayOf("2026-12-21", { status: "Late", missingOut: true, methods: ["Biometric"] });
  const row = { employeeCode: "E1", employeeName: "Achieng Otieno", department: null };
  answers({
    [`GET ${hr}/attendance/days/${today()}`]: {
      day: today(),
      holiday: "Boxing Day",
      rows: [{ ...row, day: late }],
    },
    [`GET ${hr}/attendance/months/${today().slice(0, 7)}-01`]: [
      {
        ...row,
        present: 1,
        late: 1,
        absent: 0,
        excused: 0,
        leaveDays: 0,
        hours: 8,
        days: [{ ...late, day: today() }],
      },
    ],
  });
  show(<AttendanceScreen />);
  expect(await screen.findByText("Public holiday: Boxing Day")).toBeInTheDocument();
  expect(screen.getAllByText("No clock-out")[0]).toBeInTheDocument();
  await user.click(screen.getByRole("button", { name: "Achieng Otieno" }));
  expect(open).toHaveBeenCalledWith(`/hr/attendance/E1/${today()}`);
  await user.click(screen.getByRole("tab", { name: "Month" }));
  const grid = await screen.findByRole("table", { name: "Month" });
  await user.click(within(grid).getByRole("button", { name: /: Late$/ }));
  expect(open).toHaveBeenCalledTimes(2);
});

it("marks a day, adds a missed clocking and takes one out", async () => {
  const user = userEvent.setup();
  permissions = ["hr.attendance.manage"];
  params = { code: "E1", day: "2026-12-21" };
  const one: AttendanceOne = {
    employeeCode: "E1",
    employeeName: "Achieng Otieno",
    day: dayOf("2026-12-21", { firstIn: "2026-12-21T05:00:00Z", missingOut: true, methods: ["Remote"] }),
    events: [
      {
        id: "e1",
        at: "2026-12-21T05:00:00Z",
        direction: "In",
        method: "Remote",
        placeName: "Head office",
        deviceName: null,
        latitude: -4.04,
        longitude: 39.66,
        accuracyMeters: 20,
        distanceMeters: 440000,
        note: "At the port",
        enteredBy: "achieng",
        voidedAt: null,
        voidedBy: null,
        voidReason: null,
      },
    ],
  };
  answers({
    [`GET ${hr}/attendance/days/2026-12-21/employees/E1`]: one,
    [`PUT ${hr}/attendance/days/2026-12-21/employees/E1/mark`]: one,
    [`POST ${hr}/attendance/employees/E1/events`]: one,
    [`POST ${hr}/attendance/events/e1/void`]: one,
  });
  show(<AttendanceDayScreen />);
  expect(await screen.findByText(/Remote, with location, Head office, 440,000 m away/)).toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Show on map" })).toHaveAttribute(
    "href",
    expect.stringContaining("mlat=-4.04&mlon=39.66"),
  );

  await user.click(screen.getByRole("button", { name: "Mark the day" }));
  await user.selectOptions(within(screen.getByRole("dialog")).getByLabelText("Status"), "Excused");
  await user.type(screen.getByLabelText(/Reason/), "Training");
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${hr}/attendance/days/2026-12-21/employees/E1/mark`)).toEqual({
      mark: "Excused",
      note: "Training",
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

  await user.click(screen.getByRole("button", { name: "Add a missed one" }));
  await user.type(screen.getByLabelText(/Reason/), "Forgot");
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Add a missed one" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/attendance/employees/E1/events`)).toEqual({
      at: new Date("2026-12-21T17:00").toISOString(),
      direction: "Out",
      note: "Forgot",
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

  await user.click(screen.getByRole("button", { name: /^Take out/ }));
  await user.type(screen.getByLabelText(/Reason/), "Wrong person");
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Take out" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/attendance/events/e1/void`)).toEqual({ reason: "Wrong person" }),
  );
});

it("shows the code to scan and takes a PIN, which does not stay", async () => {
  const user = userEvent.setup();
  params = { code: "HQ" };
  answers({
    [`GET ${hr}/clock/places/HQ/screen`]: {
      placeCode: "HQ",
      placeName: "Head office",
      code: "ABCD2345",
      until: new Date(Date.now() + 30_000).toISOString(),
      codeSeconds: 30,
      pin: true,
    },
    [`POST ${hr}/clock/pin`]: clocked,
  });
  show(<ClockScreen />);
  expect(await screen.findByText("ABCD2345")).toBeInTheDocument();
  expect(screen.getByTitle("Scan with your phone's camera")).toBeInTheDocument();
  await user.type(screen.getByLabelText("Staff number"), "7");
  await user.type(screen.getByLabelText("PIN"), "4821");
  await user.click(screen.getByRole("button", { name: "Clock in" }));
  expect(await screen.findByText(/^Welcome Achieng Otieno/)).toBeInTheDocument();
  expect(sent(`POST ${hr}/clock/pin`)).toEqual({
    placeCode: "HQ",
    staffNumber: "7",
    pin: "4821",
    direction: "In",
  });
  expect(screen.getByLabelText("PIN")).toHaveValue("");
});

it("sets up the week, places, readers and how staff clock in", async () => {
  const user = userEvent.setup();
  permissions = ["hr.leave.manage", "hr.attendance.manage"];
  const week = {
    days: [
      { day: "Monday", from: "08:00:00", to: "17:00:00" },
      { day: "Sunday", from: null, to: null },
    ],
    holidays: [],
  };
  const place = {
    code: "HQ",
    name: "Head office",
    latitude: null,
    longitude: null,
    radiusMeters: 100,
    scanNeedsLocation: false,
    isActive: true,
  };
  const device = {
    code: "GATE",
    name: "Gate",
    kind: "Biometric",
    placeCode: null,
    placeName: null,
    isActive: true,
    lastEventAt: null,
  };
  answers({
    [`GET ${hr}/work-week`]: week,
    [`PUT ${hr}/work-week`]: (_: unknown, body: unknown) => body,
    [`GET ${hr}/clock/choices`]: { users: [{ code: "ann", name: "Ann" }], methods: ["Scan"] },
    [`GET ${hr}/clock/places`]: [place],
    [`POST ${hr}/clock/places`]: place,
    [`GET ${hr}/clock/devices`]: [],
    [`POST ${hr}/clock/devices`]: { device, key: "secret-key" },
    [`GET ${hr}/clock/staff`]: [
      {
        employeeCode: "E1",
        employeeName: "Achieng Otieno",
        department: null,
        userName: null,
        phone: null,
        deviceNumber: null,
        mayWorkRemotely: false,
        hasPin: false,
      },
    ],
    [`PUT ${hr}/clock/staff/E1`]: { employeeName: "Achieng Otieno" },
  });
  show(<TimeSetupScreen />);
  fireEvent.change(await screen.findByLabelText("Date"), { target: { value: "2026-12-25" } });
  await user.type(screen.getByLabelText("Name"), "Christmas");
  await user.click(screen.getByRole("checkbox", { name: "Every year" }));
  await user.click(screen.getByRole("button", { name: "Add holiday" }));
  await user.click(screen.getByRole("button", { name: "Save working hours" }));
  await waitFor(() =>
    expect(sent(`PUT ${hr}/work-week`)).toEqual({
      ...week,
      holidays: [{ date: "2026-12-25", name: "Christmas", everyYear: true }],
    }),
  );

  await user.click(screen.getByRole("tab", { name: "Ways to clock in" }));
  const ways = await screen.findByRole("list", { name: "Ways to clock in" });
  expect(within(ways).getAllByText("On")).toHaveLength(1);
  expect(within(ways).getAllByText("Off")).toHaveLength(7);

  await user.click(screen.getByRole("tab", { name: "Work places" }));
  await user.click(await screen.findByRole("button", { name: "New work place" }));
  await user.type(screen.getByLabelText(/Place code/), "MSA");
  await user.type(screen.getByRole("textbox", { name: /Work place/ }), "Mombasa");
  await user.click(screen.getByRole("button", { name: "Use where I am now" }));
  await waitFor(() => expect(screen.getByLabelText(/Latitude/)).toHaveValue(-1.2864));
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`POST ${hr}/clock/places`)).toEqual({
      code: "MSA",
      name: "Mombasa",
      latitude: -1.2864,
      longitude: 36.8172,
      radiusMeters: 100,
      scanNeedsLocation: false,
      isActive: true,
    }),
  );
  await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

  await user.click(screen.getByRole("tab", { name: "Readers and USSD" }));
  await user.click(await screen.findByRole("button", { name: "New reader" }));
  await user.type(screen.getByLabelText(/Code/), "GATE");
  await user.type(screen.getByLabelText(/^Name/), "Gate");
  await user.click(screen.getByRole("button", { name: "Save" }));
  expect(await screen.findByText("secret-key")).toBeInTheDocument();
  expect(screen.getByText(/devices\/GATE\/events$/)).toBeInTheDocument();
  await user.keyboard("{Escape}");

  await user.click(screen.getByRole("tab", { name: "Staff sign-in" }));
  await user.click((await screen.findAllByRole("button", { name: "Edit Achieng Otieno" }))[0] as HTMLElement);
  await pick(user, screen.getByRole("combobox", { name: /User/ }), "Ann");
  await user.click(screen.getByRole("checkbox", { name: /May clock in from anywhere/ }));
  await user.click(screen.getByRole("button", { name: "Save" }));
  await waitFor(() =>
    expect(sent(`PUT ${hr}/clock/staff/E1`)).toEqual({
      userName: "ann",
      phone: null,
      deviceNumber: null,
      mayWorkRemotely: true,
      pin: null,
    }),
  );
});
