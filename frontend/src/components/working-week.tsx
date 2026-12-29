"use client";

import { useState } from "react";
import type { components } from "@/lib/api/schema";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ProblemMessage } from "./problem-message";
import { Button, Card, CardBody, Checkbox, Field, Input, Section, toast } from "./ui";
import { useSubmit } from "./use-submit";
import { useScreenTab } from "./workspace/workspace";

interface Day {
  day: components["schemas"]["WeekDay"];
  from: string | null;
  to: string | null;
}
interface OffDay {
  date: string;
  name: string;
}
/** A time travels with seconds; the browser's field has none. */
const short = (time: string | null) => time?.slice(0, 5) ?? "";
const long = (time: string | null) => time && `${short(time)}:00`;

/** When people work: hours per day of the week, and the days nobody does. */
export function WorkingWeekForm<T extends OffDay>({
  intro,
  days: savedDays,
  offDays: savedOff,
  texts,
  make = (day) => day as T,
  tick,
  save,
}: {
  intro: string;
  days: Day[];
  offDays: T[];
  texts: { title: string; empty: string; add: string };
  /** An added day as this module keeps it; `ticked` is the answer to `tick`. */
  make?: (day: OffDay, ticked: boolean) => T;
  /** A yes or no for each added day ("Every year"), and what the list says of a day. */
  tick?: { label: string; note: (day: T) => string | false };
  save: (days: Day[], offDays: T[]) => Promise<unknown>;
}) {
  const { setUnsaved } = useScreenTab();
  const { busy, problem, run } = useSubmit();
  const [days, setDays] = useState(savedDays);
  const [offDays, setOffDays] = useState(savedOff);
  const [date, setDate] = useState("");
  const [name, setName] = useState("");
  const [ticked, setTicked] = useState(false);
  const change = (day: Day["day"], patch: Partial<Day>) =>
    setDays((all) => all.map((d) => (d.day === day ? { ...d, ...patch } : d)));
  const submit = async () => {
    await save(
      days.map((d) => ({ ...d, from: long(d.from), to: long(d.to) })),
      offDays,
    );
    setUnsaved(false);
    toast.success(msg("desk.hours.saved"));
  };
  return (
    <form onSubmit={run(submit)} className="max-w-2xl space-y-6">
      <p className="text-muted text-sm">{intro}</p>
      <Card>
        <CardBody>
          <ul className="space-y-3">
            {days.map((d) => {
              const label = msg(`desk.day.${d.day}`);
              const works = d.from !== null;
              return (
                <li key={d.day} className="flex min-h-10 flex-wrap items-center gap-3">
                  <Checkbox
                    className="w-36"
                    label={label}
                    checked={works}
                    onCheckedChange={(on) =>
                      change(d.day, on === true ? { from: "08:00", to: "17:00" } : { from: null, to: null })
                    }
                  />
                  {works ? (
                    <span className="flex items-center gap-2">
                      <Input
                        type="time"
                        required
                        aria-label={msg("desk.hours.from", { day: label })}
                        value={short(d.from)}
                        onChange={(e) => change(d.day, { from: e.target.value })}
                      />
                      <Input
                        type="time"
                        required
                        aria-label={msg("desk.hours.to", { day: label })}
                        value={short(d.to)}
                        onChange={(e) => change(d.day, { to: e.target.value })}
                      />
                    </span>
                  ) : (
                    <span className="text-muted text-sm">{msg("desk.hours.closed")}</span>
                  )}
                </li>
              );
            })}
          </ul>
        </CardBody>
      </Card>
      <Section title={texts.title}>
        <div className="space-y-3">
          {offDays.length === 0 && <p className="text-muted">{texts.empty}</p>}
          <ul className="space-y-1 text-sm">
            {offDays.map((d) => (
              <li key={d.date} className="flex items-center gap-3">
                <span className="w-28 shrink-0">{formatDate(d.date)}</span>
                <span className="min-w-0 flex-1 break-words">
                  {d.name}
                  {tick?.note(d) && <span className="text-muted"> · {tick.note(d)}</span>}
                </span>
                <Button
                  type="button"
                  variant="ghost"
                  size="sm"
                  aria-label={msg("common.removeOne", { name: d.name })}
                  onClick={() => {
                    setOffDays((all) => all.filter((x) => x.date !== d.date));
                    setUnsaved(true);
                  }}
                >
                  {msg("common.remove")}
                </Button>
              </li>
            ))}
          </ul>
          <div className="flex flex-wrap items-end gap-3">
            <Field label={msg("desk.closedDay.date")}>
              <Input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
            </Field>
            <Field label={msg("desk.closedDay.name")} className="flex-1">
              <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
            </Field>
            {tick && (
              <Checkbox
                className="min-h-10"
                label={tick.label}
                checked={ticked}
                onCheckedChange={(on) => setTicked(on === true)}
              />
            )}
            <Button
              type="button"
              variant="secondary"
              disabled={!date || !name.trim()}
              onClick={() => {
                const others = offDays.filter((x) => x.date !== date);
                const added = make({ date, name: name.trim() }, ticked);
                setOffDays([...others, added].sort((a, b) => a.date.localeCompare(b.date)));
                setDate("");
                setName("");
                setTicked(false);
                setUnsaved(true);
              }}
            >
              {texts.add}
            </Button>
          </div>
        </div>
      </Section>
      <ProblemMessage problem={problem} />
      <Button type="submit" loading={busy}>
        {msg("desk.hours.save")}
      </Button>
    </form>
  );
}
