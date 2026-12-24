"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Field, Input, Select, toast } from "@/components/ui";
import { type Report, type ReportFormat, reportsApi, type Schedule } from "@/lib/api/reports/reports";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";
import { firstValues, ParameterFields } from "./parameters";
import { formatName, schedulesKey, useReports } from "./shared";
import { fromKept, type Timetable, toKept, type Weekday, weekdays } from "./timetable";

/** A new timetable, for `report` or one chosen here, or changes to one of the user's own. */
export function ScheduleDialog({
  report: given,
  schedule,
  onClose,
}: {
  report?: Report;
  schedule?: Schedule;
  onClose: () => void;
}) {
  const reports = useReports().data ?? [];
  const [report, setReport] = useState(given);
  const [name, setName] = useState(schedule?.name ?? given?.name ?? "");
  const [format, setFormat] = useState<ReportFormat>("csv");
  const [values, setValues] = useState(() => schedule?.parameters ?? (given ? firstValues(given, true) : {}));
  const [when, setWhen] = useState<Timetable>(() =>
    schedule ? fromKept(schedule) : { frequency: "Monthly", time: "06:00", weekday: "Monday", day: 1 },
  );
  const set = (change: Partial<Timetable>) => setWhen({ ...when, ...change });
  const kept = toKept(when);
  const choose = (code: string) => {
    const next = reports.find((r) => r.code === code);
    if (!next) return;
    if (!name || name === report?.name) setName(next.name);
    setReport(next);
    setValues(firstValues(next, true));
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={schedule ? msg("party.edit", { name: schedule.name }) : msg("rpt.schedule.new")}
      description={msg("rpt.schedule.body")}
      submitLabel={msg("rpt.schedule.save")}
      disabled={!report || !kept}
      action={async () => {
        if (!report || !kept) throw new Error("not complete"); // the button is off
        const change = { name: name.trim(), parameters: values, ...kept };
        return schedule
          ? reportsApi.changeSchedule(schedule.id, change)
          : reportsApi.addSchedule(report.code, format, change);
      }}
      refresh={[schedulesKey]}
      onDone={(s) => toast.success(msg("party.saved", { name: s.name }))}
    >
      {!schedule && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("rpt.report")} required>
            <Select value={report?.code ?? ""} onChange={(e) => choose(e.target.value)}>
              <option value="" disabled>
                {msg("rpt.pick")}
              </option>
              {[...new Set(reports.map((r) => r.module))].map((m) => (
                <optgroup key={m} label={moduleName(m)}>
                  {reports
                    .filter((r) => r.module === m)
                    .map((r) => (
                      <option key={r.code} value={r.code}>
                        {r.name}
                      </option>
                    ))}
                </optgroup>
              ))}
            </Select>
          </Field>
          <Field label={msg("rpt.file")} required>
            <Select value={format} onChange={(e) => setFormat(e.target.value as ReportFormat)}>
              <option value="csv">{formatName("csv")}</option>
              <option value="html">{formatName("html")}</option>
            </Select>
          </Field>
        </div>
      )}
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      {report && (
        <div className="grid gap-4 sm:grid-cols-2">
          <ParameterFields moving report={report} values={values} onChange={setValues} />
        </div>
      )}
      <div className="grid gap-4 sm:grid-cols-3">
        <Field label={msg("rpt.often")} required>
          <Select
            value={when.frequency}
            onChange={(e) => set({ frequency: e.target.value as Timetable["frequency"] })}
          >
            <option value="Daily">{msg("rpt.often.Daily")}</option>
            <option value="Weekly">{msg("rpt.often.Weekly")}</option>
            <option value="Monthly">{msg("rpt.often.Monthly")}</option>
          </Select>
        </Field>
        {when.frequency === "Weekly" && (
          <Field label={msg("rpt.day")} required>
            <Select value={when.weekday} onChange={(e) => set({ weekday: e.target.value as Weekday })}>
              {weekdays.map((d) => (
                <option key={d} value={d}>
                  {msg(`rpt.day.${d}`)}
                </option>
              ))}
            </Select>
          </Field>
        )}
        {when.frequency === "Monthly" && (
          <Field label={msg("rpt.dayOfMonth")} required>
            <Select value={when.day} onChange={(e) => set({ day: Number(e.target.value) })}>
              {Array.from({ length: Math.max(28, when.day) }, (_, i) => (
                <option key={String(i + 1)}>{i + 1}</option>
              ))}
            </Select>
          </Field>
        )}
        <Field label={msg("rpt.time")} required error={kept ? undefined : msg("rpt.timeImpossible")}>
          <Input
            type="time"
            value={when.time}
            onChange={(e) => e.target.value && set({ time: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}
