import type { Schedule, ScheduleChange } from "@/lib/api/reports/reports";
import { msg } from "@/lib/i18n/msg";

export const weekdays = [
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday",
  "Sunday",
] as const;
export type Weekday = (typeof weekdays)[number];

/** When a report runs, on the user's clock. The backend keeps UTC. */
export interface Timetable {
  frequency: Schedule["frequency"];
  /** "06:00" */
  time: string;
  weekday: Weekday;
  /** 1 to 28 */
  day: number;
}

const inDay = 24 * 60;

/** The same moment `minutes` later: 01:00 on Monday less 3 hours is 22:00 on Sunday. */
function shift(t: Timetable, minutes: number): Timetable {
  const [hour = 0, minute = 0] = t.time.split(":").map(Number);
  const total = hour * 60 + minute + minutes;
  const days = Math.floor(total / inDay);
  const at = total - days * inDay;
  const two = (n: number) => String(n).padStart(2, "0");
  return {
    ...t,
    time: `${two(Math.floor(at / 60))}:${two(at % 60)}`,
    weekday: weekdays[(weekdays.indexOf(t.weekday) + days + 7) % 7] ?? t.weekday,
    day: t.day + days,
  };
}

type Kept = Pick<ScheduleChange, "frequency" | "timeOfDayUtc" | "dayOfWeek" | "dayOfMonth">;

/** Null when that day of the month falls outside 1 to 28 in UTC. */
export function toKept(t: Timetable, offset = new Date().getTimezoneOffset()): Kept | null {
  const utc = shift(t, offset);
  if (t.frequency === "Monthly" && (utc.day < 1 || utc.day > 28)) return null;
  return {
    frequency: t.frequency,
    timeOfDayUtc: `${utc.time}:00`,
    dayOfWeek: t.frequency === "Weekly" ? utc.weekday : null,
    dayOfMonth: t.frequency === "Monthly" ? utc.day : null,
  };
}

export const fromKept = (s: Kept, offset = new Date().getTimezoneOffset()): Timetable =>
  shift(
    {
      frequency: s.frequency,
      time: s.timeOfDayUtc.slice(0, 5),
      weekday: s.dayOfWeek ?? "Monday",
      day: s.dayOfMonth ?? 1,
    },
    -offset,
  );

/** "Every Monday at 06:00" */
export function sayWhen({ frequency, time, weekday, day }: Timetable): string {
  if (frequency === "Daily") return msg("rpt.when.Daily", { time });
  if (frequency === "Weekly") return msg("rpt.when.Weekly", { time, day: msg(`rpt.day.${weekday}`) });
  return msg("rpt.when.Monthly", { time, day });
}
