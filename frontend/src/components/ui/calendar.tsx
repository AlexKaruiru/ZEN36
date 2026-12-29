"use client";

import { ChevronLeft, ChevronRight } from "lucide-react";
import { type ReactNode, useState } from "react";
import { cn } from "@/lib/cn";
import { addDays, endOfMonth, formatDate, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import type { Tone } from "./badge";
import { Button } from "./button";
import { Card } from "./card";
import { Segmented } from "./segmented";

export interface CalendarItem {
  id: string;
  title: string;
  /** "2026-12-24"; something that lasts several days also has its last day. */
  from: string;
  to?: string;
  /** "09:30": items with a time come after those of the whole day. */
  time?: string;
  /** A second line, for the week and the day. */
  detail?: string;
  tone?: Tone;
  onOpen?: () => void;
}

export type CalendarSpan = "month" | "week";

const tones: Record<Tone, string> = {
  neutral: "bg-subtle text-muted",
  primary: "bg-primary-soft text-on-primary-soft",
  success: "bg-success-soft text-success",
  warning: "bg-warning-soft text-warning",
  danger: "bg-danger-soft text-danger",
};
const dots: Record<Tone, string> = {
  neutral: "bg-muted",
  primary: "bg-primary",
  success: "bg-success",
  warning: "bg-warning",
  danger: "bg-danger",
};
const asDate = (day: string) => new Date(`${day}T00:00:00Z`);
const weekday = new Intl.DateTimeFormat("en-KE", { weekday: "short", timeZone: "UTC" });
const longDay = new Intl.DateTimeFormat("en-KE", { weekday: "long", timeZone: "UTC" });
/** Monday of the week the day is in. */
const monday = (day: string) => addDays(day, -((asDate(day).getUTCDay() + 6) % 7));
const firstOf = (day: string) => `${day.slice(0, 7)}-01`;

/** The first and last day a calendar shows, whole weeks from Monday: what to ask the server for. */
export function calendarRange(day: string, span: CalendarSpan) {
  const from = monday(span === "month" ? firstOf(day) : day);
  return { from, to: addDays(span === "month" ? monday(endOfMonth(firstOf(day))) : from, 6) };
}

/** What happens on one day: the whole day first, then by time. */
export const itemsOn = (items: CalendarItem[], day: string) =>
  items
    .filter((i) => i.from <= day && day <= (i.to ?? i.from))
    .sort((a, b) => (a.time ?? "").localeCompare(b.time ?? "") || a.title.localeCompare(b.title));

/** The same day a month on or back; the 31st becomes the last day of a shorter month. */
function sameDayIn(day: string, months: number) {
  const first = months < 0 ? firstOf(addDays(firstOf(day), -1)) : addDays(endOfMonth(firstOf(day)), 1);
  return [first.slice(0, 8) + day.slice(8), endOfMonth(first)].sort()[0] ?? first;
}

const FITS = 3;

/** One thing in the calendar, a button when it opens something. */
function Item({ item, full = false }: { item: CalendarItem; full?: boolean }) {
  const text = (
    <>
      {item.time && <span className="tabular-nums">{item.time} </span>}
      <span className="font-medium">{item.title}</span>
      {full && item.detail && <span className="block">{item.detail}</span>}
    </>
  );
  const look = cn(
    "block w-full rounded px-1.5 py-0.5 text-left text-xs",
    full ? "break-words" : "truncate",
    tones[item.tone ?? "primary"],
  );
  return item.onOpen ? (
    <button type="button" className={cn(look, "cursor-pointer hover:underline")} onClick={item.onOpen}>
      {text}
    </button>
  ) : (
    <span className={look}>{text}</span>
  );
}

/**
 * A calendar by month or week with whatever has a date. Choosing a day shows all of it below, which is also how a phone
 * shows the names: there a month only has room for a mark. Holidays and the like go in `marks`.
 */
export function Calendar({
  label,
  items,
  day,
  onDay,
  span,
  onSpan,
  marks = {},
  toolbar,
  dayAction,
}: {
  label: string;
  items: CalendarItem[];
  /** The chosen day; its month or week is shown. */
  day: string;
  onDay: (day: string) => void;
  span: CalendarSpan;
  onSpan: (span: CalendarSpan) => void;
  /** Names of special days by day: { "2026-12-25": "Christmas" }. */
  marks?: Record<string, string>;
  toolbar?: ReactNode;
  /** A button for the chosen day, such as "Book". */
  dayAction?: (day: string) => ReactNode;
}) {
  const { from, to } = calendarRange(day, span);
  const days: string[] = [];
  for (let d = from; d <= to; d = addDays(d, 1)) days.push(d);
  const now = today();
  const move = (by: 1 | -1) => onDay(span === "month" ? sameDayIn(day, by) : addDays(day, 7 * by));
  const chosen = itemsOn(items, day);
  return (
    <section aria-label={label} className="space-y-4">
      <div className="flex flex-wrap items-center gap-2">
        <Button variant="secondary" aria-label={msg(`calendar.before.${span}`)} onClick={() => move(-1)}>
          <ChevronLeft aria-hidden />
        </Button>
        <Button variant="secondary" aria-label={msg(`calendar.after.${span}`)} onClick={() => move(1)}>
          <ChevronRight aria-hidden />
        </Button>
        <Button variant="secondary" onClick={() => onDay(now)}>
          {msg("calendar.today")}
        </Button>
        <h2 className="mr-auto px-2 font-semibold text-lg" aria-live="polite">
          {span === "month" ? formatMonth(firstOf(day)) : `${formatDate(from)} – ${formatDate(to)}`}
        </h2>
        {toolbar}
        <Segmented
          label={msg("calendar.span")}
          options={[
            { value: "month", label: msg("calendar.month") },
            { value: "week", label: msg("calendar.week") },
          ]}
          value={span}
          onChange={onSpan}
        />
      </div>
      <Card className="overflow-hidden">
        <table className="w-full table-fixed border-collapse text-sm" aria-label={label}>
          <thead>
            <tr>
              {days.slice(0, 7).map((d) => (
                <th key={d} scope="col" className="px-1 py-2 font-medium text-muted text-xs sm:text-sm">
                  {weekday.format(asDate(d))}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {Array.from({ length: days.length / 7 }, (_, w) => days.slice(w * 7, w * 7 + 7)).map((week) => (
              <tr key={week[0]}>
                {week.map((d) => {
                  const all = itemsOn(items, d);
                  const shown = span === "week" || all.length <= FITS ? all : all.slice(0, FITS - 1);
                  const outside = span === "month" && d.slice(0, 7) !== day.slice(0, 7);
                  return (
                    <td
                      key={d}
                      className={cn(
                        "border-line border-t align-top not-first:border-l",
                        outside && "bg-subtle/50",
                        d === day && "bg-primary-soft/40",
                      )}
                    >
                      <div
                        className={cn("space-y-1 p-1", span === "week" ? "min-h-40" : "min-h-14 sm:min-h-28")}
                      >
                        <button
                          type="button"
                          aria-pressed={d === day}
                          aria-current={d === now ? "date" : undefined}
                          aria-label={[
                            `${longDay.format(asDate(d))} ${formatDate(d)}`,
                            marks[d],
                            all.length > 0 && msg("calendar.count", { count: all.length }),
                          ]
                            .filter(Boolean)
                            .join(", ")}
                          className={cn(
                            "flex size-7 cursor-pointer items-center justify-center rounded-full tabular-nums hover:bg-subtle pointer-coarse:size-9",
                            outside && "text-muted",
                            d === now && "bg-primary font-semibold text-on-primary hover:bg-primary",
                          )}
                          onClick={() => onDay(d)}
                        >
                          {Number(d.slice(8))}
                        </button>
                        {marks[d] && (
                          <span className="hidden truncate text-warning text-xs sm:block" title={marks[d]}>
                            {marks[d]}
                          </span>
                        )}
                        <div className="hidden space-y-1 sm:block">
                          {shown.map((i) => (
                            <Item key={i.id} item={i} full={span === "week"} />
                          ))}
                          {shown.length < all.length && (
                            <button
                              type="button"
                              className="cursor-pointer px-1.5 text-muted text-xs hover:underline"
                              onClick={() => onDay(d)}
                            >
                              {msg("calendar.more", { count: all.length - shown.length })}
                            </button>
                          )}
                        </div>
                        {/* A phone: one mark per thing, their names stand below once the day is chosen. */}
                        <span aria-hidden className="flex flex-wrap justify-center gap-0.5 sm:hidden">
                          {all.slice(0, 4).map((i) => (
                            <span
                              key={i.id}
                              className={cn("size-1.5 rounded-full", dots[i.tone ?? "primary"])}
                            />
                          ))}
                        </span>
                      </div>
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </Card>
      <Card className="space-y-2 p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h3 className="font-semibold">
            {longDay.format(asDate(day))}, {formatDate(day)}
            {marks[day] && <span className="font-normal text-warning"> · {marks[day]}</span>}
          </h3>
          {dayAction?.(day)}
        </div>
        {chosen.length ? (
          <ul className="space-y-1">
            {chosen.map((i) => (
              <li key={i.id} className="max-w-2xl">
                <Item item={i} full />
              </li>
            ))}
          </ul>
        ) : (
          <p className="text-muted text-sm">{msg("calendar.nothing")}</p>
        )}
      </Card>
    </section>
  );
}

/** The day and the span a calendar shows, with the days to ask the server for. */
export function useCalendar(start: CalendarSpan = "month") {
  const [day, onDay] = useState(today);
  const [span, onSpan] = useState<CalendarSpan>(start);
  return { range: calendarRange(day, span), props: { day, onDay, span, onSpan } };
}

export type Layout = "list" | "calendar";

/** "List" or "Calendar", above anything with dates. */
export function LayoutSwitch({ value, onChange }: { value: Layout; onChange: (layout: Layout) => void }) {
  return (
    <Segmented
      label={msg("calendar.layout")}
      options={[
        { value: "list", label: msg("calendar.asList") },
        { value: "calendar", label: msg("calendar.asCalendar") },
      ]}
      value={value}
      onChange={onChange}
    />
  );
}
