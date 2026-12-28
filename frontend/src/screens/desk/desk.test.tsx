// @vitest-environment jsdom
import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { beforeEach, expect, it, vi } from "vitest";
import type { Performance, StaffTicket, StaffTicketRow, TicketEvent, TicketMove } from "@/lib/api/desk/desk";
import { fakeBackend, pick, show } from "@/test/harness";
import PerformanceScreen from "./performance";
import SetupScreen from "./setup";
import TicketScreen, { eventText } from "./ticket";
import TicketsScreen from "./tickets";

const open = vi.fn();
let permissions: string[] = [];
vi.mock("@/components/workspace/workspace", () => ({
  useWorkspace: () => ({ open, userName: "ann" }),
  useScreenTab: () => ({ params: { id: "t1" }, setTitle: () => {}, setUnsaved: () => {} }),
  useCan: (p: string) => permissions.includes(p),
  ScreenLink: (props: { href: string; children: ReactNode }) => <a {...props}>{props.children}</a>,
}));
const { answers, calls, sent } = fakeBackend();
beforeEach(() => {
  permissions = [];
  open.mockReset();
});

const desk = "/api/v1/desk";
const nothing = { edit: false, assign: false, delete: false };
const row: StaffTicketRow = {
  id: "t1",
  number: "ST-1",
  title: "Printer is broken",
  category: "IT",
  severity: "High",
  status: "Open",
  stage: "Assigned",
  createdBy: "Ann",
  assignedTo: "bob",
  openedAt: "2026-12-28T07:00:00Z",
  answerBy: "2026-12-28T09:00:00Z",
  dueAt: "2026-12-29T07:00:00Z",
  answeredAt: null,
  resolvedAt: null,
  late: false,
  escalated: false,
};
const event = (id: string, more: Partial<TicketEvent>): TicketEvent => ({
  id,
  kind: "Created",
  by: "ann",
  at: "2026-12-28T07:00:00Z",
  from: null,
  to: null,
  note: null,
  ...more,
});
const ticket: StaffTicket = {
  ...row,
  description: "Second floor",
  categoryId: "c1",
  escalateTo: "boss",
  resolvedBy: null,
  resolution: null,
  comments: [{ id: "m1", body: "Paper jam", writtenBy: "bob", writtenAt: "2026-12-28T08:00:00Z" }],
  files: [
    {
      id: "f1",
      commentId: "m1",
      fileName: "jam.mp4",
      sizeBytes: 2048,
      addedBy: "bob",
      addedAt: "2026-12-28T08:00:00Z",
      canRemove: false,
    },
    {
      id: "f2",
      commentId: null,
      fileName: "floor.png",
      sizeBytes: 100,
      addedBy: "ann",
      addedAt: "2026-12-28T07:00:00Z",
      canRemove: true,
    },
  ],
  events: [event("e1", { to: "bob" }), event("e2", { kind: "Commented", by: "bob", note: "Paper jam" })],
  can: nothing,
  moves: [],
};
const to = (name: string, kind: TicketMove["kind"]): TicketMove => ({ stageId: `s-${name}`, name, kind });
const choices = {
  people: [
    { code: "ann", name: "Ann Wanjiru" },
    { code: "bob", name: "Bob Otieno" },
    { code: "cy", name: "Cy Mutua" },
  ],
  categories: [{ id: "c1", name: "IT", escalateTo: "boss", isActive: true }],
  severities: [
    { severity: "High", meaning: "One person cannot work.", answerHours: 2, resolveHours: 9 },
    { severity: "Normal", meaning: "Something needs doing.", answerHours: 4, resolveHours: 27 },
  ],
  maxFileMegabytes: 50,
};
const picture = new File(["x"], "screen.png", { type: "image/png" });

it("shows open tickets first, and mine or the late ones when asked", async () => {
  answers({
    [`GET ${desk}/tickets`]: [
      row,
      { ...row, id: "t2", title: "Leave form", assignedTo: "ANN", createdBy: "bob", late: true },
      { ...row, id: "t3", title: "Old chair", status: "Resolved", late: true },
    ],
  });
  const user = userEvent.setup();
  show(<TicketsScreen />);
  expect((await screen.findAllByText("Printer is broken"))[0]).toBeVisible();
  expect(screen.queryByText("Old chair")).toBeNull();
  await user.selectOptions(screen.getByLabelText("Show"), "Mine to do");
  expect(screen.queryByText("Printer is broken")).toBeNull();
  await user.click(screen.getAllByRole("button", { name: "Leave form" })[0] as HTMLElement);
  expect(open).toHaveBeenCalledWith("/desk/tickets/t2");
  await user.selectOptions(screen.getByLabelText("Show"), "All, closed ones too");
  await waitFor(() => expect(calls()).toContain(`GET ${desk}/tickets?withClosed=true`));
});

it("makes a ticket with files, and a refused file does not make it twice", async () => {
  let tries = 0;
  answers({
    [`GET ${desk}/tickets`]: [],
    [`GET ${desk}/choices`]: choices,
    [`POST ${desk}/tickets`]: ticket,
    [`POST ${desk}/tickets/t1/files`]: () =>
      tries++ ? ticket.files[1] : { status: 400, detail: "The file is empty." },
  });
  const user = userEvent.setup();
  show(<TicketsScreen />);
  await user.click(await screen.findByRole("button", { name: "New ticket" }));
  const box = within(screen.getByRole("dialog"));
  expect(box.getByRole("button", { name: "Create ticket" })).toBeDisabled();
  await user.type(box.getByLabelText(/^Title/), " Printer is broken ");
  await pick(user, await box.findByLabelText(/^Category/), "IT");
  expect(box.getByText("If it gets late, boss is told.")).toBeVisible();
  await user.selectOptions(box.getByLabelText(/^Severity/), "High");
  expect(box.getByText(/Answer within 2 and solve within 9 working hours/)).toBeVisible();
  await pick(user, box.getByLabelText(/^Assigned to/), "Bob");
  const [input] = box.getAllByLabelText("Add files");
  await user.upload(input as HTMLElement, [picture, new File(["y"], "note.pdf")]);
  await user.upload(input as HTMLElement, new File(["z"], "wrong.pdf"));
  await user.click(box.getByRole("button", { name: "Leave out wrong.pdf" }));
  await user.click(box.getByRole("button", { name: "Create ticket" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/desk/tickets/t1"));
  expect(sent(`POST ${desk}/tickets`)).toEqual({
    title: "Printer is broken",
    description: null,
    categoryId: "c1",
    severity: "High",
    assignedTo: "bob",
  });
  expect(calls().filter((c) => c === `POST ${desk}/tickets`)).toHaveLength(1);
  expect(calls().filter((c) => c.endsWith("/files"))).toHaveLength(2);
});

it("offers only the steps the backend allows, and passes a ticket on", async () => {
  answers({
    [`GET ${desk}/tickets/t1`]: {
      ...ticket,
      can: { ...nothing, assign: true },
      moves: [to("Working", "InProgress")],
    },
    [`GET ${desk}/choices`]: choices,
    [`POST ${desk}/tickets/t1/assign`]: ticket,
  });
  const user = userEvent.setup();
  show(<TicketScreen />);
  expect(await screen.findByRole("button", { name: "Start work" })).toBeVisible();
  for (const name of ["Edit", "Delete", "Mark as solved", "Close", "Open again", "Change stage"]) {
    expect(screen.queryByRole("button", { name })).toBeNull();
  }
  await user.click(screen.getByRole("button", { name: "Pass on" }));
  const box = within(screen.getByRole("dialog"));
  await pick(user, box.getByLabelText(/^To/), "Cy");
  await user.type(box.getByLabelText("Note for them"), "Knows printers");
  await user.click(box.getByRole("button", { name: "Pass on" }));
  await waitFor(() =>
    expect(sent(`POST ${desk}/tickets/t1/assign`)).toEqual({ assignedTo: "cy", note: "Knows printers" }),
  );
});

it("comments with a file, plays a video, removes only one's own file, and tells what happened", async () => {
  answers({
    [`GET ${desk}/tickets/t1`]: ticket,
    [`POST ${desk}/tickets/t1/comments`]: { ...ticket.comments[0], id: "m2" },
    [`POST ${desk}/tickets/t1/files`]: ticket.files[0],
    [`GET ${desk}/tickets/t1/files/f1`]: () => new Response("video"),
    [`DELETE ${desk}/tickets/t1/files/f2`]: null,
  });
  vi.stubGlobal("URL", Object.assign(URL, { createObjectURL: () => "blob:x", revokeObjectURL: () => {} }));
  const user = userEvent.setup();
  show(<TicketScreen />);
  await user.type(await screen.findByLabelText(/^Write a comment/), "See picture");
  await user.upload(
    screen.getAllByLabelText("Add files").find((e) => e.tagName === "INPUT") as HTMLElement,
    picture,
  );
  await user.click(screen.getByRole("button", { name: "Add comment" }));
  await waitFor(() => expect(sent(`POST ${desk}/tickets/t1/files`)).toMatchObject({ commentId: "m2" }));
  expect(sent(`POST ${desk}/tickets/t1/comments`)).toEqual({ text: "See picture" });
  await waitFor(() => expect(screen.getByLabelText(/^Write a comment/)).toHaveValue(""));

  await user.click(screen.getByRole("button", { name: "View jam.mp4" }));
  await waitFor(() => expect(document.querySelector("video")).toHaveAttribute("src", "blob:x"));
  await user.keyboard("{Escape}");

  expect(screen.queryByRole("button", { name: "Remove jam.mp4" })).toBeNull();
  await user.click(screen.getByRole("button", { name: "Remove floor.png" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Remove" }));
  await waitFor(() => expect(calls()).toContain(`DELETE ${desk}/tickets/t1/files/f2`));

  await user.click(screen.getByRole("tab", { name: "Activity" }));
  const lines = within(screen.getByRole("list", { name: "Activity" })).getAllByRole("listitem");
  expect(lines[0]).toHaveTextContent("bob commented");
  expect(lines[1]).toHaveTextContent("ann made the ticket for bob");
});

it("says each step in words", () => {
  const said = (more: Partial<TicketEvent>) => eventText(event("e", more));
  expect(said({})).toBe("ann made the ticket");
  expect(said({ kind: "Assigned", from: "bob", to: "cy" })).toBe("ann passed it from bob to cy");
  expect(said({ kind: "Assigned", to: "cy" })).toBe("ann gave it to cy");
  expect(said({ kind: "Assigned", from: "bob", to: "ann" })).toBe("ann took it");
  expect(said({ kind: "Edited", from: "Low", to: "High" })).toBe("ann changed the severity from Low to High");
  expect(said({ kind: "Escalated", by: "system:desk", to: "boss" })).toBe("Late: boss was told");
  expect(said({ kind: "Closed", by: "system:desk" })).toBe("Closed by itself");
  expect(said({ kind: "Closed" })).toBe("ann closed it");
  expect(said({ kind: "Resolved", from: "Working", to: "QA testing" })).toBe(
    "ann marked it as solved (QA testing)",
  );
  expect(said({ kind: "Moved", from: "Done", to: "QA testing" })).toBe(
    "ann moved it from Done to QA testing",
  );
});

it("closes, reopens and deletes", async () => {
  answers({
    [`GET ${desk}/tickets/t1`]: {
      ...ticket,
      status: "Resolved",
      can: { ...nothing, delete: true },
      moves: [
        to("In progress", "InProgress"),
        to("Back again", "Reopened"),
        to("QA testing", "Testing"),
        to("Closed", "Closed"),
      ],
    },
    [`POST ${desk}/tickets/t1/move`]: { status: 409, detail: "Someone else changed this just now." },
    [`DELETE ${desk}/tickets/t1`]: null,
  });
  const user = userEvent.setup();
  show(<TicketScreen />);
  await user.click(await screen.findByRole("button", { name: "Open again" }));
  const box = within(screen.getByRole("dialog"));
  await user.type(box.getByLabelText(/^What is still wrong/), "Jams again");
  await user.click(box.getByRole("button", { name: "Open again" }));
  expect(await box.findByText("Someone else changed this just now.")).toBeVisible();
  expect(sent(`POST ${desk}/tickets/t1/move`)).toEqual({ stageId: "s-Back again", text: "Jams again" });
  await user.click(box.getByRole("button", { name: "Cancel" }));
  await user.click(screen.getByRole("button", { name: "Delete" }));
  await user.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Delete" }));
  await waitFor(() => expect(open).toHaveBeenCalledWith("/desk/tickets"));
});

it("sends a ticket to a client's own stage, and asks what was done when that solves it", async () => {
  answers({
    [`GET ${desk}/tickets/t1`]: {
      ...ticket,
      status: "InProgress",
      stage: "Working",
      moves: [to("Waiting for parts", "InProgress"), to("Done", "Solved"), to("QA testing", "Testing")],
    },
    [`POST ${desk}/tickets/t1/move`]: { ...ticket, stage: "QA testing" },
  });
  const user = userEvent.setup();
  show(<TicketScreen />);
  expect(await screen.findByText("Working")).toBeVisible();
  expect(screen.getByRole("button", { name: "Mark as solved" })).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Change stage" }));
  const box = within(screen.getByRole("dialog"));
  expect(box.getByLabelText("Note")).not.toBeRequired();
  await user.selectOptions(box.getByLabelText(/^Stage/), "QA testing");
  await user.type(box.getByLabelText(/^What was done/), "New roller");
  await user.click(box.getByRole("button", { name: "Change stage" }));
  await waitFor(() =>
    expect(sent(`POST ${desk}/tickets/t1/move`)).toEqual({ stageId: "s-QA testing", text: "New roller" }),
  );
});

it("puts the stages in order, renames, adds and takes one out of use", async () => {
  const stages = [
    { id: "s1", name: "New", kind: "New", isActive: true },
    { id: "s2", name: "Support testing", kind: "Testing", isActive: true },
    { id: "s3", name: "Closed", kind: "Closed", isActive: true },
  ];
  answers({
    [`GET ${desk}/categories`]: [],
    [`GET ${desk}/stages`]: stages,
    [`PUT ${desk}/stages`]: stages,
  });
  const user = userEvent.setup();
  show(<SetupScreen />);
  await user.click(screen.getByRole("tab", { name: "Stages" }));
  expect(await screen.findByRole("button", { name: "Move New up" })).toBeDisabled();
  await user.type(screen.getByLabelText("Name"), "QA testing");
  await user.selectOptions(screen.getByLabelText("What it means"), "Testing");
  expect(screen.getByText(/does not close by itself/)).toBeVisible();
  await user.click(screen.getByRole("button", { name: "Add stage" }));
  await user.click(screen.getByRole("button", { name: "Move QA testing up" }));
  await user.click(screen.getByRole("checkbox", { name: "Support testing in use" }));
  fireEvent.change(screen.getByLabelText("Name of New"), { target: { value: "Reported" } });
  await user.click(screen.getByRole("button", { name: "Save stages" }));
  await waitFor(() =>
    expect(sent(`PUT ${desk}/stages`)).toEqual([
      { id: "s1", name: "Reported", kind: "New", isActive: true },
      { id: null, name: "QA testing", kind: "Testing", isActive: true },
      { id: "s2", name: "Support testing", kind: "Testing", isActive: false },
      { id: "s3", name: "Closed", kind: "Closed", isActive: true },
    ]),
  );
});

it("sets up categories, severities and working hours", async () => {
  const week = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"].map(
    (day, i) => ({
      day,
      from: i < 5 ? "08:00:00" : null,
      to: i < 5 ? "17:00:00" : null,
    }),
  );
  const hours = { timeZone: "UTC+03:00", days: week, closedDays: [{ date: "2027-01-01", name: "New Year" }] };
  answers({
    [`GET ${desk}/choices`]: choices,
    [`GET ${desk}/categories`]: choices.categories,
    [`PUT ${desk}/categories/c1`]: choices.categories[0],
    [`PUT ${desk}/severities/High`]: choices.severities[0],
    [`GET ${desk}/working-hours`]: hours,
    [`PUT ${desk}/working-hours`]: hours,
  });
  const user = userEvent.setup();
  show(<SetupScreen />);
  const [editIt] = await screen.findAllByRole("button", { name: "Edit IT" });
  await user.click(editIt as HTMLElement);
  let box = within(screen.getByRole("dialog"));
  await pick(user, await box.findByLabelText(/^Told when late/), "Cy");
  await user.click(box.getByRole("switch", { name: "In use" }));
  await user.click(box.getByRole("button", { name: "Save category" }));
  await waitFor(() =>
    expect(sent(`PUT ${desk}/categories/c1`)).toEqual({ name: "IT", escalateTo: "cy", isActive: false }),
  );

  await user.click(screen.getByRole("tab", { name: "Severities" }));
  const [editHigh] = await screen.findAllByRole("button", { name: "Edit High" });
  await user.click(editHigh as HTMLElement);
  expect(screen.queryByRole("button", { name: "Add" })).toBeNull();
  box = within(screen.getByRole("dialog"));
  fireEvent.change(box.getByLabelText(/^Working hours to solve/), { target: { value: "8" } });
  await user.click(box.getByRole("button", { name: "Save" }));
  await waitFor(() => expect(sent(`PUT ${desk}/severities/High`)).toMatchObject({ resolveHours: 8 }));

  await user.click(screen.getByRole("tab", { name: "Working hours" }));
  await user.click(await screen.findByRole("checkbox", { name: "Saturday" }));
  fireEvent.change(screen.getByLabelText("Saturday to"), { target: { value: "12:30" } });
  await user.click(screen.getByRole("checkbox", { name: "Friday" }));
  fireEvent.change(screen.getByLabelText("Date"), { target: { value: "2026-12-26" } });
  await user.type(screen.getByLabelText("Name"), "Boxing Day");
  await user.click(screen.getByRole("button", { name: "Add closed day" }));
  await user.click(screen.getByRole("button", { name: "Save working hours" }));
  await waitFor(() => expect(calls()).toContain(`PUT ${desk}/working-hours`));
  const body = sent(`PUT ${desk}/working-hours`);
  expect(body.days[5]).toEqual({ day: "Saturday", from: "08:00:00", to: "12:30:00" });
  expect(body.days[4]).toEqual({ day: "Friday", from: null, to: null });
  expect(body.closedDays.map((d: { name: string }) => d.name)).toEqual(["Boxing Day", "New Year"]);
});

it("ranks people for the days chosen", async () => {
  const bob: Performance = {
    rank: 1,
    person: "bob",
    name: "Bob Otieno",
    solved: 8,
    onTime: 6,
    late: 2,
    onTimePercent: 75,
    answerHours: 1.5,
    solveHours: 7.25,
    reopened: 1,
    openNow: 3,
    lateNow: 0,
  };
  const none = { rank: null, solved: 0, onTimePercent: null, answerHours: null, solveHours: null };
  answers({ [`GET ${desk}/performance`]: [bob, { ...bob, ...none, person: "cy", name: "Cy Mutua" }] });
  show(<PerformanceScreen />);
  const table = within(await screen.findByRole("table"));
  expect(table.getByText("Bob Otieno")).toBeVisible();
  expect(table.getByText("7.25")).toBeVisible();
  expect(table.getAllByText("–")).toHaveLength(4);
  fireEvent.change(screen.getByLabelText("From"), { target: { value: "2026-10-01" } });
  await waitFor(() => expect(calls().some((c) => c.includes("performance?from=2026-10-01"))).toBe(true));
});
