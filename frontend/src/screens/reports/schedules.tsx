"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { reportsApi, type Schedule } from "@/lib/api/reports/reports";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { sayValues } from "./parameters";
import { ScheduleDialog } from "./schedule-dialog";
import { formatName, paths, reportName, schedulesKey, useReports } from "./shared";
import { fromKept, sayWhen } from "./timetable";

/** Reports that run by themselves. The files land in the report runs. */
export default function ReportSchedulesScreen() {
  const { open, userName } = useWorkspace();
  const seesAll = useCan("rpt.runs.view_all");
  const reports = useReports().data;
  const schedules = useQuery({ queryKey: schedulesKey, queryFn: reportsApi.schedules });
  const [editing, setEditing] = useState<Schedule | "new" | null>(null);
  const [switching, setSwitching] = useState<Schedule | null>(null);
  const find = (s: Schedule) => reports?.find((r) => r.code === s.reportCode);
  const columns: Column<Schedule>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    {
      id: "report",
      accessorFn: (s) => `${reportName(reports, s.reportCode)} ${sayValues(find(s), s.parameters)}`,
      header: msg("rpt.report"),
      cell: ({ row: { original: s } }) => (
        <>
          {reportName(reports, s.reportCode)}
          <span className="block text-muted text-xs">
            {[sayValues(find(s), s.parameters), formatName(s.format)].filter(Boolean).join(" · ")}
          </span>
        </>
      ),
    },
    { id: "when", accessorFn: (s) => sayWhen(fromKept(s)), header: msg("rpt.when") },
    {
      id: "next",
      accessorFn: (s) => (s.isActive ? s.nextRunAt : ""),
      header: msg("rpt.next"),
      cell: ({ row: { original: s } }) => s.isActive && formatDateTime(s.nextRunAt),
    },
    {
      accessorKey: "lastRunAt",
      header: msg("rpt.last"),
      cell: ({ row: { original: s } }) => s.lastRunAt && formatDateTime(s.lastRunAt),
    },
    ...(seesAll ? [{ accessorKey: "owner", header: msg("rpt.owner") } as Column<Schedule>] : []),
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
    {
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: s } }) => (
        <span className="flex flex-wrap gap-1">
          {s.owner === userName && find(s) && (
            <Button size="sm" variant="ghost" onClick={() => setEditing(s)}>
              {msg("common.edit")}
            </Button>
          )}
          <Button size="sm" variant="ghost" onClick={() => setSwitching(s)}>
            {msg(s.isActive ? "common.deactivate" : "common.activate")}
          </Button>
        </span>
      ),
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.rpt.schedules")}
        description={msg("rpt.schedules.intro")}
        actions={
          <>
            <Button variant="secondary" onClick={() => open(paths.runs)}>
              {msg("menu.rpt.runs")}
            </Button>
            <Button onClick={() => setEditing("new")}>
              <Plus aria-hidden />
              {msg("rpt.schedule.new")}
            </Button>
          </>
        }
      />
      <QueryState query={schedules}>
        {(all) => (
          <DataTable
            label={msg("menu.rpt.schedules")}
            columns={columns}
            rows={all}
            rowId={(s) => s.id}
            empty={<EmptyState title={msg("rpt.schedules.empty")} />}
          />
        )}
      </QueryState>
      {editing === "new" && <ScheduleDialog onClose={() => setEditing(null)} />}
      {editing && editing !== "new" && (
        <ScheduleDialog report={find(editing)} schedule={editing} onClose={() => setEditing(null)} />
      )}
      {switching && (
        <SetActiveDialog
          record={switching}
          effect={msg(switching.isActive ? "rpt.schedule.off" : "rpt.schedule.on")}
          action={(isActive) => reportsApi.setScheduleActive(switching.id, isActive)}
          refresh={[schedulesKey]}
          onClose={() => setSwitching(null)}
        />
      )}
    </>
  );
}
