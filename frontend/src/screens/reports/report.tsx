"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { CalendarClock, Download } from "lucide-react";
import { type FormEvent, useEffect, useMemo, useState } from "react";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { toProblem } from "@/lib/api/problem";
import {
  type Report,
  type ReportColumn,
  type ReportFormat,
  type ReportResult,
  reportsApi,
  type Values,
} from "@/lib/api/reports/reports";
import { formatDate, formatDateTime, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { firstValues, ParameterFields, sayValues } from "./parameters";
import { ScheduleDialog } from "./schedule-dialog";
import { formatName, runsKey, useReports } from "./shared";

/** Any report of any module: what it asks for, then its rows. */
export default function ReportScreen() {
  const { code = "" } = useScreenTab().params;
  return (
    <QueryState query={useReports()}>
      {(all) => {
        const report = all.find((r) => r.code === code);
        return report ? (
          <ReportPage report={report} />
        ) : (
          <EmptyState title={msg("rpt.unknown")} description={msg("rpt.unknownBody")} />
        );
      }}
    </QueryState>
  );
}

function ReportPage({ report }: { report: Report }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(report.name), [setTitle, report.name]);
  const canSchedule = useCan("rpt.schedules.manage");
  const [values, setValues] = useState(() => firstValues(report, false));
  const [scheduling, setScheduling] = useState(false);
  const run = useMutation({ mutationFn: () => reportsApi.run(report.code, values) });
  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!run.isPending) run.mutate();
  };
  return (
    <>
      <PageHeader
        title={report.name}
        description={report.description}
        actions={
          canSchedule && (
            <Button variant="secondary" onClick={() => setScheduling(true)}>
              <CalendarClock aria-hidden />
              {msg("rpt.schedule")}
            </Button>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <form onSubmit={submit} data-unsaved-ignore className="space-y-4">
              {report.parameters.length > 0 && (
                <div className="grid items-end gap-4 sm:grid-cols-2 lg:grid-cols-4">
                  <ParameterFields report={report} values={values} onChange={setValues} />
                </div>
              )}
              <Button type="submit" loading={run.isPending}>
                {msg("rpt.run")}
              </Button>
            </form>
          </CardBody>
        </Card>
        <ProblemMessage problem={run.error ? toProblem(run.error) : null} />
        {run.data && <Result key={run.submittedAt} result={run.data} />}
      </div>
      {scheduling && <ScheduleDialog report={report} onClose={() => setScheduling(false)} />}
    </>
  );
}

type Row = { id: string; cells: unknown[] };

function show(value: unknown, type: ReportColumn["type"]): string {
  if (value == null) return "";
  if (typeof value === "number") return type === "Money" ? formatMoney(value) : formatNumber(value);
  const text = String(value);
  if (type === "Date") return text.length > 10 ? formatDateTime(text) : formatDate(text);
  return text;
}

function Result({ result }: { result: ReportResult }) {
  const { report } = result;
  const columns = useMemo(
    () =>
      report.columns.map(
        (c, i): Column<Row> => ({
          id: c.key,
          header: c.label,
          accessorFn: (row) => row.cells[i] ?? "",
          meta: { numeric: c.type === "Money" || c.type === "Number", primary: i === 0 },
          cell: ({ row }) => show(row.original.cells[i], c.type),
        }),
      ),
    [report],
  );
  const rows = useMemo(
    () => result.rows.map((cells, i): Row => ({ id: String(i), cells: cells as unknown[] })),
    [result],
  );
  const used = sayValues(report, result.parameters);
  return (
    <section aria-label={msg("rpt.result")} className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-muted text-sm">
          {[used, msg("rpt.rows", { count: formatNumber(result.totalRows) })].filter(Boolean).join(" · ")}
        </p>
        {result.totalRows > 0 && <Downloads result={result} />}
      </div>
      {result.truncated && <Alert>{msg("rpt.truncated", { shown: formatNumber(rows.length) })}</Alert>}
      <Totals result={result} />
      <DataTable
        label={report.name}
        columns={columns}
        rows={rows}
        rowId={(r) => r.id}
        pageSize={50}
        empty={<EmptyState title={msg("rpt.empty")} />}
      />
    </section>
  );
}

/** The last line of the report. A single total carries the name it has there, such as "Net profit". */
function Totals({ result: { report, rows, totals, notes } }: { result: ReportResult }) {
  const cells = (totals ?? []) as unknown[];
  const numbers = cells.flatMap((value, i) => {
    const column = report.columns[i];
    return typeof value === "number" && column ? [{ value, column }] : [];
  });
  const name = cells.find((v): v is string => typeof v === "string");
  const sums = rows.length > 0 ? numbers : []; // zeros say nothing
  if (sums.length === 0 && notes.length === 0) return null;
  return (
    <Card>
      <CardBody className="space-y-3">
        <Facts
          items={sums.map(({ value, column }) => ({
            label: numbers.length === 1 && name ? name : msg("rpt.total", { name: column.label }),
            value: <span className="tabular-nums">{show(value, column.type)}</span>,
          }))}
        />
        {notes.length > 0 && <p className="text-muted text-sm">{notes.join(" · ")}</p>}
      </CardBody>
    </Card>
  );
}

/** Every row as a file, for the same days as on the screen. */
function Downloads({ result }: { result: ReportResult }) {
  const queries = useQueryClient();
  const values: Values = Object.fromEntries(
    Object.entries(result.parameters).map(([name, v]) => [name, v == null ? null : String(v)]),
  );
  const save = useMutation({
    mutationFn: async (format: ReportFormat) => {
      const run = await reportsApi.export(result.report.code, format, values);
      queries.invalidateQueries({ queryKey: runsKey });
      await reportsApi.download(run);
    },
    onError: (error) => toast.error(toProblem(error).detail ?? toProblem(error).title ?? ""),
  });
  return (
    <div className="flex flex-wrap gap-2">
      {(["csv", "html"] as const).map((format) => (
        <Button
          key={format}
          variant="secondary"
          size="sm"
          loading={save.isPending && save.variables === format}
          disabled={save.isPending}
          onClick={() => save.mutate(format)}
        >
          <Download aria-hidden />
          {formatName(format)}
        </Button>
      ))}
    </div>
  );
}
