// @vitest-environment jsdom
import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { ResultSlip } from "@/lib/api/school/school";
import { today } from "@/lib/format";
import { fakeBackend, pick, show } from "@/test/harness";
import AttendanceScreen from "./attendance";
import BoardingScreen from "./boarding";
import ExamScreen from "./exam";
import ExamsScreen from "./exams";
import FeesScreen from "./fees";
import MarkSheetScreen from "./mark-sheet";
import { slipPaper } from "./result-slip";
import ResultsScreen from "./results";
import RosterScreen from "./roster";
import SchoolSetupScreen from "./setup";
import { currentTerm, streamName } from "./shared";
import StudentScreen from "./student";
import StudentsScreen from "./students";
import TimetableScreen from "./timetable";
import NewTimetableScreen from "./timetable-new";

const tab = vi.hoisted(() => ({
  params: {} as Record<string, string>,
  open: vi.fn(),
  close: vi.fn(),
  setTitle: vi.fn(),
  setUnsaved: vi.fn(),
  permissions: new Set<string>(),
}));
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open: tab.open, userName: "mary" }),
  useScreenTab: () => ({
    params: tab.params,
    setTitle: tab.setTitle,
    setUnsaved: tab.setUnsaved,
    close: tab.close,
  }),
  useCan: (permission: string) => tab.permissions.has(permission),
  ScreenLink: ({ href, children }: { href: string; children: ReactNode }) => <a href={href}>{children}</a>,
}));

const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  tab.params = {};
  for (const f of [tab.open, tab.close, tab.setUnsaved]) f.mockReset();
  tab.permissions = new Set([
    "edu.setup.manage",
    "edu.students.manage",
    "edu.attendance.take",
    "edu.fees.manage",
    "edu.fees.bill",
    "edu.exams.manage",
    "edu.exams.publish",
    "edu.results.view",
    "edu.duty.manage",
    "edu.boarding.manage",
    "edu.timetable.manage",
  ]);
});

const year = Number(today().slice(0, 4));
const term = (number: number, startDate: string, endDate: string) => ({
  id: `t${number}`,
  code: `${year}-T${number}`,
  year,
  number,
  name: `Term ${number} ${year}`,
  startDate,
  endDate,
});
const terms = [term(1, `${year - 1}-01-01`, `${year - 1}-12-31`), term(3, `${year}-01-01`, `${year}-12-31`)];
const now = `${year}-T3`;
const stream = (code: string, name: string) => ({
  id: code,
  code,
  gradeCode: "G7",
  name,
  campus: null,
  isActive: true,
});
const grades = [
  {
    id: "g7",
    code: "G7",
    name: "Grade 7",
    level: 7,
    isActive: true,
    streams: [stream("7E", "East"), stream("7W", "West")],
  },
];
const subjects = [
  { id: "m", code: "MAT", name: "Mathematics", department: null, isActive: true },
  { id: "e", code: "ENG", name: "English", department: null, isActive: true },
];
const teaches = (streamCode: string, subjectCode: string | null, staffNo: string, teacherName: string) => ({
  year,
  streamCode,
  subjectCode,
  staffNo,
  teacherName,
  userName: staffNo === "T1" ? "Mary" : null,
});
const teachers = [
  teaches("7W", null, "T1", "Mary Wanjiku"),
  teaches("7W", "ENG", "T1", "Mary Wanjiku"),
  teaches("7W", "MAT", "T2", "David Kiprono"),
];
const student = (admissionNo: string, fullName: string, streamCode: string) => ({
  id: admissionNo,
  admissionNo,
  fullName,
  firstName: fullName.split(" ")[0],
  lastName: fullName.split(" ")[1],
  status: "Active",
  admittedOn: `${year}-01-05`,
  customerCode: `STU-${admissionNo}`,
  year,
  gradeCode: "G7",
  streamCode,
});
const students = [student("A1", "Amina Otieno", "7E"), student("B1", "Brian Kamau", "7W")];
const scales = [{ code: "STD", name: "Standard", bands: [] }];
const v1 = (path: string, method = "GET") => `${method} /api/v1/edu/${path}`;
const base = {
  [v1("choices")]: {
    feesReady: true,
    currencyCode: "KES",
    users: [{ code: "mary", name: "Mary Wanjiku" }],
    campuses: [],
    incomeAccounts: [{ code: "4800", name: "School fees", type: "Income" }],
  },
  [v1("terms")]: terms,
  [v1("grades")]: grades,
  [v1("subjects")]: subjects,
  [v1("teachers")]: teachers,
  [v1("grading-scales")]: scales,
  [v1("students")]: students,
};
const button = (name: string | RegExp) => screen.findByRole("button", { name });
const dialog = async () => within(await screen.findByRole("dialog"));
const table = async (name: string) => within(await screen.findByRole("table", { name }));

describe("shared", () => {
  it("knows the term of a day, also in the holidays", () => {
    const [first, second] = [term(1, "2026-01-05", "2026-04-03"), term(2, "2026-05-04", "2026-08-01")];
    const at = (day: string) => currentTerm([first, second], day)?.number;
    expect([at("2025-12-24"), at("2026-02-01"), at("2026-04-20"), at("2026-12-24")]).toEqual([1, 1, 1, 2]);
    expect(currentTerm([], "2026-01-01")).toBeUndefined();
  });
  it("calls a class by its grade unless its own name says it", () => {
    expect(streamName(grades, "7E")).toBe("Grade 7 East");
    expect(streamName([{ ...grades[0], streams: [stream("7E", "7 East")] }] as typeof grades, "7E")).toBe(
      "7 East",
    );
    expect(streamName(undefined, "7E")).toBe("7E");
  });
});

describe("set-up", () => {
  it("makes a term with its usual code and name", async () => {
    const user = userEvent.setup();
    answers({ ...base, [v1("terms", "POST")]: terms[0] });
    show(<SchoolSetupScreen />);
    await user.click(await button("Add"));
    const box = await dialog();
    await user.selectOptions(box.getByLabelText(/Term number/), "2");
    await user.type(box.getByLabelText(/First day/), `${year}-05-04`);
    await user.type(box.getByLabelText(/Last day/), `${year}-08-01`);
    await user.click(box.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain(v1("terms", "POST")));
    expect(sent(v1("terms", "POST"))).toEqual({
      code: `${year}-T2`,
      year,
      number: 2,
      name: `Term 2 ${year}`,
      startDate: `${year}-05-04`,
      endDate: `${year}-08-01`,
    });
  });

  it("knows a teacher again by the staff number", async () => {
    const user = userEvent.setup();
    answers({ ...base, [v1("teachers", "POST")]: teachers[0] });
    show(<SchoolSetupScreen />);
    await user.click(await screen.findByRole("tab", { name: "Teachers" }));
    await user.click(await button("Add"));
    const box = await dialog();
    await user.selectOptions(box.getByLabelText(/^Class/), "7E");
    await user.selectOptions(box.getByLabelText("Subject"), "ENG");
    await user.type(box.getByLabelText(/Staff number/), "t1");
    await user.click(box.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain(v1("teachers", "POST")));
    expect(sent(v1("teachers", "POST"))).toMatchObject({
      streamCode: "7E",
      subjectCode: "ENG",
      teacherName: "Mary Wanjiku",
      userName: "Mary",
    });
  });
});

describe("students", () => {
  it("filters by class and opens a student", async () => {
    const user = userEvent.setup();
    answers(base);
    show(<StudentsScreen />);
    const list = await table("Students");
    await user.selectOptions(await screen.findByLabelText("Class"), "7W");
    expect(list.queryByText("Amina Otieno")).toBeNull();
    await user.click(list.getByRole("button", { name: "Brian Kamau" }));
    expect(tab.open).toHaveBeenCalledWith("/school/students/B1");
  });

  it("moves a year up and names who could not be placed", async () => {
    const user = userEvent.setup();
    answers({
      ...base,
      [v1("students/promote", "POST")]: { toYear: year + 1, promoted: 40, graduated: 12, unplaced: ["B1"] },
    });
    show(<StudentsScreen />);
    await user.click(await button("Move everyone up"));
    const box = await dialog();
    expect(box.getByText(/Everyone in Grade 7 graduates/)).toBeVisible();
    await user.click(box.getByRole("button", { name: "Move everyone up" }));
    expect(await screen.findByText(/please place them by hand: B1/)).toBeVisible();
    expect(sent(v1("students/promote", "POST"))).toEqual({ fromYear: year });
  });

  it("shows what a student was charged and changes the extras", async () => {
    const user = userEvent.setup();
    tab.params = { no: "A1" };
    answers({
      ...base,
      [v1("students/A1")]: students[0],
      [v1("fees/statement/A1")]: {
        admissionNo: "A1",
        name: "Amina Otieno",
        customerCode: "STU-A1",
        billed: 18000,
        discount: 0,
        invoices: [
          {
            termCode: now,
            sequence: 1,
            invoiceNumber: "INV-7",
            billedAt: "2026-09-01T08:00:00Z",
            amount: 18000,
            discount: 0,
            items: [{ description: "Tuition", charged: 18000 }],
          },
        ],
      },
      [v1("fees/options")]: {
        termCode: now,
        admissionNo: "A1",
        available: ["Lunch", "Transport"],
        taken: ["Lunch"],
      },
      [v1("fees/options", "PUT")]: { termCode: now, admissionNo: "A1", available: [], taken: [] },
    });
    show(<StudentScreen />);
    expect(await (await table("Charges")).findByText("INV-7")).toBeVisible();
    await user.click(await button("Change"));
    const box = await dialog();
    await user.click(box.getByRole("checkbox", { name: "Transport" }));
    await user.click(box.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain(v1("fees/options", "PUT")));
    expect(sent(v1("fees/options", "PUT")).items).toEqual(["Lunch", "Transport"]);
  });
});

describe("attendance", () => {
  const line = (admissionNo: string, name: string) => ({ admissionNo, name, status: null, note: null });
  const register = {
    streamCode: "7W",
    date: today(),
    present: 0,
    absent: 0,
    late: 0,
    excused: 0,
    notMarked: 2,
    students: [line("B1", "Brian Kamau"), line("B2", "Faith Njeri")],
  };
  it("opens the class teacher's own register, everyone present until changed", async () => {
    const user = userEvent.setup();
    answers({ ...base, [v1("attendance")]: register, [v1("attendance", "POST")]: register });
    show(<AttendanceScreen />);
    expect(await screen.findByText(/Not taken yet/)).toBeVisible();
    const faith = within(screen.getByRole("group", { name: "Faith Njeri" }));
    expect(faith.getByRole("radio", { name: "Present" })).toBeChecked();
    await user.click(faith.getByRole("radio", { name: "Absent" }));
    await user.type(screen.getByLabelText("Note for Faith Njeri"), "Sick");
    expect(screen.getByText("1 of 2 here")).toBeVisible();
    await user.click(await button("Save register"));
    await waitFor(() => expect(tab.setUnsaved).toHaveBeenCalledWith(false));
    expect(sent(v1("attendance", "POST"))).toEqual({
      streamCode: "7W",
      date: today(),
      marks: [
        { admissionNo: "B1", status: "Present", note: null },
        { admissionNo: "B2", status: "Absent", note: "Sick" },
      ],
    });
  });
});

describe("fees", () => {
  const structure = {
    termCode: now,
    gradeCode: "G7",
    billed: false,
    total: 32000,
    lines: [
      {
        description: "Tuition",
        incomeAccountCode: "4800",
        amount: 18000,
        boardersOnly: false,
        optional: false,
      },
      {
        description: "Boarding",
        incomeAccountCode: "4800",
        amount: 14000,
        boardersOnly: true,
        optional: false,
      },
    ],
  };
  it("sets the same fees for grades from one to another", async () => {
    const user = userEvent.setup();
    answers({
      ...base,
      [v1("fees/structures/list")]: [],
      [v1("fees/structures/slab", "PUT")]: [structure],
    });
    show(<FeesScreen />);
    await user.click(await button("Set fees"));
    const box = await dialog();
    await user.selectOptions(box.getByLabelText(/For grade/), "G7");
    await user.type(box.getByLabelText(/^Item/), "Tuition");
    await user.type(box.getByLabelText(/^Amount/), "18,000");
    await pick(user, box.getByRole("combobox", { name: /Income account/ }), "4800");
    await user.click(box.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain(v1("fees/structures/slab", "PUT")));
    expect(sent(v1("fees/structures/slab", "PUT"))).toEqual({
      termCode: now,
      fromGradeCode: "G7",
      toGradeCode: "G7",
      lines: [structure.lines[0]],
    });
  });

  it("only shows fees that are billed", async () => {
    const user = userEvent.setup();
    answers({ ...base, [v1("fees/structures/list")]: [{ ...structure, billed: true }] });
    show(<FeesScreen />);
    const list = await table("Fees per grade");
    expect(await list.findByText("18,000.00")).toBeVisible(); // everyone pays
    await user.click(await list.findByRole("button", { name: "Grade 7" }));
    const box = await dialog();
    expect(box.getByText(/cannot change/)).toBeVisible();
    expect(box.queryByRole("button", { name: "Save" })).toBeNull();
  });

  it("bills a term and says who failed", async () => {
    const user = userEvent.setup();
    answers({
      ...base,
      [v1("fees/structures/list")]: [structure],
      [v1("fees/bill", "POST")]: {
        billed: 5,
        alreadyBilled: 1,
        amount: 96500,
        discount: 0,
        failed: [{ admissionNo: "B1", code: "ar.x", message: "The period is closed." }],
      },
    });
    show(<FeesScreen />);
    await user.click(await button("Bill fees"));
    await user.click((await dialog()).getByRole("button", { name: "Bill fees" }));
    expect(await screen.findByText("Students billed: 5, in all 96,500.00")).toBeVisible();
    expect(screen.getByText("B1: The period is closed.")).toBeVisible();
    expect(sent(v1("fees/bill", "POST"))).toEqual({ termCode: now, gradeCode: null });
  });
});

describe("exams", () => {
  const exam = {
    id: "x",
    code: "OPEN",
    name: "Opener",
    termCode: now,
    year,
    satOn: `${year}-09-18`,
    outOf: 50,
    scaleCode: "STD",
    published: false,
    publishedBy: null,
  };
  const sheet = (subjectCode: string, entered: number, canEnter: boolean) => ({
    streamCode: "7W",
    gradeCode: "G7",
    subjectCode,
    teacherName: "Mary",
    entered,
    students: 3,
    canEnter,
  });

  it("adds a combined result only when the shares make 100", async () => {
    const user = userEvent.setup();
    answers({
      ...base,
      [v1("exams")]: [exam, { ...exam, id: "y", code: "END", name: "End of term" }],
      [v1("combinations")]: [],
      [v1("combinations", "POST")]: {},
    });
    show(<ExamsScreen />);
    await user.click(await screen.findByRole("tab", { name: "Combined results" }));
    await user.click(await button("Add"));
    const box = await dialog();
    await user.type(box.getByLabelText(/Name/), "Term 3");
    await user.type(box.getByLabelText(/Code/), "T3");
    await user.selectOptions(box.getByLabelText("Exam 1"), "OPEN");
    await user.type(box.getByLabelText("Share in % 1"), "30");
    await user.selectOptions(box.getByLabelText("Exam 2"), "END");
    await user.type(box.getByLabelText("Share in % 2"), "60");
    const save = box.getByRole("button", { name: "Save" });
    expect(save).toBeDisabled();
    await user.clear(box.getByLabelText("Share in % 2"));
    await user.type(box.getByLabelText("Share in % 2"), "70");
    await user.click(save);
    await waitFor(() => expect(calls()).toContain(v1("combinations", "POST")));
    expect(sent(v1("combinations", "POST"))).toMatchObject({
      termCode: null,
      scaleCode: "STD",
      parts: [
        { examCode: "OPEN", weight: 30 },
        { examCode: "END", weight: 70 },
      ],
    });
  });

  it("warns about missing marks before publishing, and opens a sheet", async () => {
    const user = userEvent.setup();
    tab.params = { code: "OPEN" };
    answers({
      ...base,
      [v1("exams/OPEN")]: { exam, sheets: [sheet("MAT", 1, true), sheet("ENG", 3, false)] },
      [v1("exams/OPEN/publish", "POST")]: { ...exam, published: true },
    });
    show(<ExamScreen />);
    const list = await table("Mark sheets");
    await user.click(await list.findByRole("button", { name: "Enter marks" }));
    expect(tab.open).toHaveBeenCalledWith("/school/exams/OPEN/7W/MAT");
    expect(screen.queryByRole("button", { name: "Remove" })).toBeNull(); // it has marks
    await user.click(await button("Publish"));
    const box = await dialog();
    expect(box.getByText(/Marks still missing: 2/)).toBeVisible();
    await user.click(box.getByRole("button", { name: "Publish" }));
    await waitFor(() => expect(calls()).toContain(v1("exams/OPEN/publish", "POST")));
  });

  it("sends an empty mark as not sat, never as 0", async () => {
    const user = userEvent.setup();
    tab.params = { code: "OPEN", stream: "7W", subject: "MAT" };
    answers({
      ...base,
      [v1("exams/OPEN/marks")]: {
        examCode: "OPEN",
        streamCode: "7W",
        subjectCode: "MAT",
        outOf: 50,
        published: false,
        students: [
          { admissionNo: "B1", name: "Brian Kamau", score: 31.5 },
          { admissionNo: "B2", name: "Faith Njeri", score: 12 },
          { admissionNo: "B3", name: "Kevin Otieno", score: null },
        ],
      },
      [v1("exams/OPEN/marks", "POST")]: { saved: 2, removed: 1 },
    });
    show(<MarkSheetScreen />);
    await user.clear(await screen.findByLabelText("Mark of Faith Njeri"));
    const kevin = screen.getByLabelText("Mark of Kevin Otieno");
    await user.type(kevin, "51");
    expect(await button("Save marks")).toBeDisabled(); // more than 50
    await user.clear(kevin);
    await user.type(kevin, "0");
    expect(screen.getByText("2 of 3")).toBeVisible();
    await user.click(await button("Save marks"));
    await waitFor(() => expect(tab.setUnsaved).toHaveBeenCalledWith(false));
    expect(sent(v1("exams/OPEN/marks", "POST")).marks).toEqual([
      { admissionNo: "B1", score: 31.5 },
      { admissionNo: "B2", score: null },
      { admissionNo: "B3", score: 0 },
    ]);
  });

  it("ranks in the grade, or in one class", async () => {
    const user = userEvent.setup();
    const row = (admissionNo: string, name: string, streamCode: string, gradePosition: number) => ({
      admissionNo,
      name,
      streamCode,
      gradePosition,
      gradeCount: 3,
      streamPosition: 1,
      streamCount: 1,
      subjects: 2,
      total: 150,
      mean: 75,
      meanGrade: "B",
      meanPoints: 9,
    });
    tab.params = { source: "OPEN" };
    answers({
      ...base,
      [v1("exams")]: [exam],
      [v1("combinations")]: [],
      [v1("results")]: [row("A1", "Amina Otieno", "7E", 1), row("B1", "Brian Kamau", "7W", 3)],
    });
    show(<ResultsScreen />);
    const list = await table("Merit list");
    expect(screen.getByText(/Not published yet/)).toBeVisible();
    expect(list.getByRole("row", { name: /Brian Kamau/ })).toHaveTextContent(/^3/);
    await user.selectOptions(screen.getByLabelText("Class"), "7W");
    expect(list.getByRole("row", { name: /Brian Kamau/ })).toHaveTextContent(/^1/);
    await user.click(list.getByRole("button", { name: "Brian Kamau" }));
    expect(tab.open).toHaveBeenCalledWith("/school/results/OPEN/B1");
  });

  it("puts the whole report card on paper", () => {
    const doc = slipPaper({
      source: "OPEN",
      sourceName: "Opener",
      admissionNo: "B1",
      name: "Brian Kamau",
      gradeName: "Grade 7",
      streamName: "West",
      classTeacher: null,
      mean: 75,
      meanGrade: "B",
      total: 150,
      streamPosition: 1,
      streamCount: 20,
      gradePosition: 3,
      gradeCount: 41,
      subjects: [
        {
          subjectCode: "MAT",
          subjectName: "Mathematics",
          score: 80,
          grade: "A",
          points: 12,
          remark: "Excellent",
          streamPosition: 1,
          gradePosition: 2,
          teacher: "David Kiprono",
        },
      ],
    } as ResultSlip);
    expect(doc.facts).toContainEqual({ label: "Position in grade", value: "3 of 41" });
    expect(doc.tables[0]?.rows[0]?.cells).toEqual([
      "Mathematics",
      80,
      "A",
      12,
      1,
      2,
      "Excellent",
      "David Kiprono",
    ]);
  });
});

describe("care", () => {
  it("swaps a duty with someone who is not on it", async () => {
    const user = userEvent.setup();
    tab.params = { code: "D1" };
    const roster = {
      code: "D1",
      name: "Term 3 duty",
      termCode: now,
      startDate: `${year}-01-01`,
      endDate: `${year}-12-31`,
      teachersPerSlot: 1,
      slotLength: "Week",
      slots: [
        { from: `${year}-01-01`, to: `${year}-12-31`, teachers: [{ staffNo: "T1", name: "Mary Wanjiku" }] },
      ],
      shortSlots: [],
    };
    answers({ ...base, [v1("duty-rosters/D1")]: roster, [v1("duty-rosters/D1/swap", "POST")]: roster });
    show(<RosterScreen />);
    await user.click(await (await table("Term 3 duty")).findByRole("button", { name: "Swap" }));
    const box = await dialog();
    await pick(user, box.getByRole("combobox", { name: /Comes/ }), "T2");
    await user.click(box.getByRole("button", { name: "Swap" }));
    await waitFor(() => expect(calls()).toContain(v1("duty-rosters/D1/swap", "POST")));
    expect(sent(v1("duty-rosters/D1/swap", "POST"))).toEqual({
      date: `${year}-01-01`,
      fromStaffNo: "T1",
      toStaffNo: "T2",
      toName: "David Kiprono",
    });
  });

  it("gives a bed where one is free", async () => {
    const user = userEvent.setup();
    const dorm = (dormitoryCode: string, dormitoryName: string, free: number) => ({
      dormitoryCode,
      dormitoryName,
      gender: null,
      capacity: 10,
      occupied: 10 - free,
      free,
    });
    answers({
      ...base,
      [v1("boarding/boarders")]: [],
      [v1("boarding/occupancy")]: [dorm("ELGON", "Elgon", 4), dorm("KENYA", "Kenya", 0)],
      [v1("boarding/allocations", "POST")]: {},
    });
    show(<BoardingScreen />);
    await user.click(await button("Give a bed"));
    const box = await dialog();
    await pick(user, box.getByRole("combobox", { name: /Student/ }), "Amina");
    expect(await box.findByRole("option", { name: "Kenya (0 free)" })).toBeDisabled();
    await user.selectOptions(box.getByLabelText(/Dormitory/), "ELGON");
    await user.click(box.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(calls()).toContain(v1("boarding/allocations", "POST")));
    expect(sent(v1("boarding/allocations", "POST"))).toEqual({
      admissionNo: "A1",
      termCode: now,
      dormitoryCode: "ELGON",
      bedNo: null,
    });
  });
});

describe("timetable", () => {
  const lesson = (streamCode: string, day: number, period: number, subjectCode: string, staffNo: string) => ({
    day,
    period,
    streamCode,
    subjectCode,
    staffNo,
    teacherName: staffNo === "T1" ? "Mary Wanjiku" : "David Kiprono",
  });
  const timetable = {
    code: "TT",
    name: "Term 3",
    termCode: now,
    daysPerWeek: 5,
    periodsPerDay: 2,
    maxSubjectPerDay: 2,
    teacherMaxPerDay: 0,
    published: true,
    requirements: [],
    unavailable: [],
    lessons: [lesson("7W", 1, 1, "MAT", "T2"), lesson("7W", 2, 1, "ENG", "T1")],
    unplaced: [],
  };

  it("shows a teacher their own week first, and moves a lesson of a class", async () => {
    const user = userEvent.setup();
    tab.params = { code: "TT" };
    answers({
      ...base,
      [v1("timetables/TT")]: timetable,
      [v1("timetables/TT/move", "POST")]: timetable,
    });
    show(<TimetableScreen />);
    const own = await table("Mary Wanjiku");
    expect(own.getByText("Grade 7 West")).toBeVisible();
    expect(own.queryByText("Mathematics")).toBeNull();
    await user.selectOptions(screen.getByLabelText("Show"), "s 7W");
    await user.click(await button("Monday, lesson 1: Mathematics, David Kiprono"));
    await user.click((await dialog()).getByRole("button", { name: "Move to another time" }));
    await user.click(await button("Move to Friday, lesson 2"));
    await waitFor(() => expect(calls()).toContain(v1("timetables/TT/move", "POST")));
    expect(sent(v1("timetables/TT/move", "POST"))).toEqual({
      streamCode: "7W",
      day: 1,
      period: 1,
      toDay: 5,
      toPeriod: 2,
    });
  });

  it("keeps the reason when a move clashes", async () => {
    const user = userEvent.setup();
    tab.params = { code: "TT" };
    answers({
      ...base,
      [v1("timetables/TT")]: timetable,
      [v1("timetables/TT/move", "POST")]: {
        status: 400,
        detail: "Cannot move: David Kiprono teaches 7E then.",
      },
    });
    show(<TimetableScreen />);
    await table("Mary Wanjiku");
    await user.selectOptions(screen.getByLabelText("Show"), "s 7W");
    await user.click(await button(/Monday, lesson 1/));
    await user.click((await dialog()).getByRole("button", { name: "Move to another time" }));
    await user.click(await button("Move to Tuesday, lesson 2"));
    expect(await screen.findByText(/David Kiprono teaches 7E then/)).toBeVisible();
  });

  it("makes one from who teaches what", async () => {
    const user = userEvent.setup();
    answers({ ...base, [v1("timetables", "POST")]: timetable });
    show(<NewTimetableScreen />);
    await user.type(await screen.findByLabelText(/^Name/), "Term 3");
    await user.type(screen.getByLabelText(/^Code/), "TT");
    const maths = await screen.findByLabelText("Mathematics");
    await user.clear(maths);
    await user.type(maths, "41");
    expect(await button("Make timetable")).toBeDisabled(); // more than the week holds
    await user.clear(maths);
    await user.type(maths, "0");
    await user.click(await button("Make timetable"));
    await waitFor(() => expect(tab.open).toHaveBeenCalledWith("/school/timetable/TT"));
    expect(sent(v1("timetables", "POST"))).toMatchObject({
      termCode: now,
      daysPerWeek: 5,
      periodsPerDay: 8,
      autoGenerate: true,
      requirements: [{ streamCode: "7W", subjectCode: "ENG", lessonsPerWeek: 5 }],
      unavailable: [],
    });
    expect(tab.close).toHaveBeenCalled();
  });
});
