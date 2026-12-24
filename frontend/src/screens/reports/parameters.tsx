"use client";

import { AmountInput, Checkbox, Field, Input, MonthInput, Select } from "@/components/ui";
import type { Report, ReportParameter, Values } from "@/lib/api/reports/reports";
import { addDays, formatDate, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** Days and months that move with the calendar, for reports that run by themselves. */
const movingDays = [
  "@today",
  "@yesterday",
  "@monthStart",
  "@monthEnd",
  "@prevMonthStart",
  "@prevMonthEnd",
  "@yearStart",
  "@prevYearEnd",
] as const;
const movingMonths = { "@prevMonth": "@prevMonthYear", "@month": "@year" } as const;
const movingYears = ["@year", "@prevYear"] as const;
type Moving = (typeof movingDays)[number] | keyof typeof movingMonths | (typeof movingYears)[number];
const movingName = (value: string) => msg(`rpt.moving.${value.slice(1)}` as `rpt.moving.${"today"}`);
const isMoving = (value: string): value is Moving => value.startsWith("@");

/** A year and a month belong together: one field. */
const hasMonth = (report: Report) =>
  report.parameters.some((p) => p.name === "year") && report.parameters.some((p) => p.name === "month");
const single = (report: Report) =>
  report.parameters.filter((p) => !(hasMonth(report) && (p.name === "year" || p.name === "month")));

/** What most people ask for: this month until today, or last month. */
export function firstValues(report: Report, moving: boolean): Values {
  const now = today();
  const last = addDays(`${now.slice(0, 7)}-01`, -1);
  const values: Values = {};
  if (hasMonth(report)) {
    values.year = moving ? "@prevMonthYear" : last.slice(0, 4);
    values.month = moving ? "@prevMonth" : String(Number(last.slice(5, 7)));
  }
  for (const p of single(report)) {
    if (p.type === "Date" && p.required) {
      const from = p.name === "from";
      if (moving) values[p.name] = from ? "@prevMonthStart" : "@prevMonthEnd";
      else values[p.name] = from ? `${now.slice(0, 7)}-01` : now;
    } else if (p.name === "year") values[p.name] = moving ? "@year" : now.slice(0, 4);
    else values[p.name] = null;
  }
  return values;
}

function shown(p: ReportParameter, value: string): string {
  if (isMoving(value)) return movingName(value);
  if (p.type === "Date") return formatDate(value.slice(0, 10));
  if (p.type === "Boolean") return msg(value.toLowerCase() === "true" ? "rpt.yes" : "rpt.no");
  return value;
}

/** "From: 01 Dec 2026, To: 24 Dec 2026" */
export function sayValues(report: Report | undefined, values: Record<string, unknown>): string {
  const text = (name: string) => (values[name] == null ? "" : String(values[name]));
  if (!report)
    return Object.keys(values)
      .filter(text)
      .map((name) => `${name}: ${text(name)}`)
      .join(", ");
  const said: string[] = [];
  const [year, month] = [text("year"), text("month")];
  if (hasMonth(report) && year && month) {
    said.push(isMoving(month) ? movingName(month) : formatMonth(`${year}-${month.padStart(2, "0")}-01`));
  }
  for (const p of single(report)) {
    const value = text(p.name);
    if (value) said.push(`${p.label}: ${shown(p, value)}`);
  }
  return said.join(", ");
}

/** What a report asks for. moving: "last month" and the like, instead of fixed days. */
export function ParameterFields({
  report,
  values,
  onChange,
  moving = false,
}: {
  report: Report;
  values: Values;
  onChange: (values: Values) => void;
  moving?: boolean;
}) {
  const set = (change: Values) => onChange({ ...values, ...change });
  const { year, month } = values;
  return (
    <>
      {hasMonth(report) && (
        <Field label={msg("month.pick")} required>
          {moving ? (
            <MovingSelect
              choices={Object.keys(movingMonths)}
              value={month ?? ""}
              fixed={year && month ? `${month}/${year}` : ""}
              required
              onChange={(m) =>
                set({ month: m, year: m ? movingMonths[m as keyof typeof movingMonths] : null })
              }
            />
          ) : (
            <MonthInput
              value={year && month ? `${year}-${month.padStart(2, "0")}-01` : ""}
              onChange={(m) =>
                set({ year: m.slice(0, 4) || null, month: m ? String(Number(m.slice(5, 7))) : null })
              }
            />
          )}
        </Field>
      )}
      {single(report).map((p) => {
        const value = values[p.name] ?? "";
        const change = (v: string) => set({ [p.name]: v || null });
        if (p.type === "Boolean")
          return (
            <Checkbox
              key={p.name}
              label={p.label}
              checked={value === "true"}
              onCheckedChange={(on) => change(on === true ? "true" : "")}
            />
          );
        const isYear = p.type === "Number" && p.name === "year";
        return (
          <Field key={p.name} label={p.label} required={p.required}>
            {moving && (p.type === "Date" || isYear) ? (
              <MovingSelect
                choices={p.type === "Date" ? movingDays : movingYears}
                value={value}
                fixed={value && shown(p, value)}
                required={p.required}
                onChange={change}
              />
            ) : p.type === "Date" ? (
              <Input type="date" value={value} onChange={(e) => change(e.target.value)} />
            ) : p.type === "Number" ? (
              <AmountInput value={value} onChange={(e) => change(e.target.value)} />
            ) : (
              <Input value={value} maxLength={200} onChange={(e) => change(e.target.value)} />
            )}
          </Field>
        );
      })}
    </>
  );
}

function MovingSelect({
  choices,
  value,
  fixed,
  required,
  onChange,
}: {
  choices: readonly string[];
  value: string;
  /** How to show a value that is not one of the choices. */
  fixed: string;
  required?: boolean;
  onChange: (value: string) => void;
}) {
  return (
    <Select value={value} onChange={(e) => onChange(e.target.value)}>
      {!required && <option value="">{msg("rpt.notSet")}</option>}
      {value !== "" && !choices.includes(value) && <option value={value}>{fixed}</option>}
      {choices.map((c) => (
        <option key={c} value={c}>
          {movingName(c)}
        </option>
      ))}
    </Select>
  );
}
