// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, expect, test, vi } from "vitest";
import { Calendar, type CalendarItem, calendarRange, itemsOn, useCalendar } from "./calendar";

afterEach(cleanup);

const items: CalendarItem[] = [
  { id: "1", title: "Leave of Amina", from: "2026-12-30", to: "2027-01-02" },
  { id: "2", title: "Late call", from: "2027-01-01", time: "15:00" },
  { id: "3", title: "Early call", from: "2027-01-01", time: "08:30", detail: "Room 4" },
  { id: "4", title: "VAT", from: "2027-01-01", tone: "danger" },
];

test("asks for whole weeks from Monday, also around a year's end", () => {
  expect(calendarRange("2027-01-15", "month")).toEqual({ from: "2026-12-28", to: "2027-01-31" });
  expect(calendarRange("2026-11-10", "month")).toEqual({ from: "2026-10-26", to: "2026-12-06" });
  expect(calendarRange("2027-01-03", "week")).toEqual({ from: "2026-12-28", to: "2027-01-03" });
});

test("a day has what lasts over it, whole days before times", () => {
  expect(itemsOn(items, "2027-01-01").map((i) => i.id)).toEqual(["1", "4", "3", "2"]);
  expect(itemsOn(items, "2027-01-03")).toEqual([]);
});

function Shown({ day, onOpen }: { day: string; onOpen?: () => void }) {
  const { props } = useCalendar();
  return (
    <Calendar
      {...props}
      label="Everything"
      items={items.map((i) => ({ ...i, onOpen }))}
      day={props.day.startsWith("2027") || props.day.startsWith("2026-11") ? props.day : day}
      marks={{ "2027-01-01": "New Year" }}
    />
  );
}

test("a full day is cut short in the month and whole below it; an entry opens", () => {
  const onOpen = vi.fn();
  render(<Shown day="2027-01-05" onOpen={onOpen} />);
  expect(screen.getByRole("heading", { name: "Jan 2027" })).toBeDefined();
  expect(screen.getByText("Nothing on this day.")).toBeDefined();

  fireEvent.click(screen.getByRole("button", { name: /1 Jan 2027, New Year, entries: 4/i }));
  expect(screen.getByRole("button", { name: "2 more" })).toBeDefined();
  const list = screen.getByRole("list");
  expect(within(list).getAllByRole("listitem")).toHaveLength(4);
  fireEvent.click(within(list).getByRole("button", { name: /Early call/ }));
  expect(onOpen).toHaveBeenCalledOnce();
});

test("months move by one and a long day fits the shorter month", () => {
  const onDay = vi.fn();
  const show = (day: string, span: "month" | "week" = "month") =>
    render(<Calendar label="x" items={[]} day={day} onDay={onDay} span={span} onSpan={() => {}} />);
  const { unmount } = show("2027-01-31");
  fireEvent.click(screen.getByRole("button", { name: "Month after" }));
  expect(onDay).toHaveBeenLastCalledWith("2027-02-28");
  fireEvent.click(screen.getByRole("button", { name: "Month before" }));
  expect(onDay).toHaveBeenLastCalledWith("2026-12-31");
  unmount();
  show("2027-01-31", "week");
  fireEvent.click(screen.getByRole("button", { name: "Week after" }));
  expect(onDay).toHaveBeenLastCalledWith("2027-02-07");
});
