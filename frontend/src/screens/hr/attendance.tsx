"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  type Column,
  DataTable,
  EmptyState,
  Input,
  MonthGrid,
  MonthInput,
  PageHeader,
  Tabs,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type AttendanceMonthRow, type AttendanceRow, attendanceApi } from "@/lib/api/hr/attendance";
import { formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { cellsOf, DayBadge, statusText, timeOrNone, waysText } from "./attendance-parts";
import { paths } from "./shared";

export default function AttendanceScreen() {
  return (
    <>
      <PageHeader title={msg("menu.hr.attendance")} description={msg("hr.attendance.intro")} />
      <Tabs
        tabs={[
          { id: "day", label: msg("hr.attendance.day"), content: <Day /> },
          { id: "month", label: msg("hr.attendance.month"), content: <Month /> },
        ]}
      />
    </>
  );
}

const useOpenDay = () => {
  const { open } = useWorkspace();
  return (code: string, day: string) => open(`${paths.attendance}/${encodeURIComponent(code)}/${day}`);
};

const dayColumns: Column<AttendanceRow>[] = [
  { accessorKey: "employeeName", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "department", header: msg("hr.department") },
  {
    id: "status",
    accessorFn: (r) => statusText(r.day),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <DayBadge day={row.original.day} />,
  },
  { id: "in", accessorFn: (r) => timeOrNone(r.day.firstIn), header: msg("hr.firstIn") },
  { id: "out", accessorFn: (r) => timeOrNone(r.day.lastOut), header: msg("hr.lastOut") },
  {
    id: "hours",
    accessorFn: (r) => r.day.hours || null,
    header: msg("hr.hours"),
    meta: { numeric: true },
    cell: ({ row }) => (row.original.day.hours ? formatNumber(row.original.day.hours) : ""),
  },
  { id: "ways", accessorFn: (r) => waysText(r.day), header: msg("hr.way") },
  { id: "note", accessorFn: (r) => r.day.note, header: msg("ledger.col.memo") },
];

function Day() {
  const openDay = useOpenDay();
  const [day, setDay] = useState(today());
  const register = useQuery({
    queryKey: ["hr", "attendance", day],
    queryFn: () => attendanceApi.day(day),
    enabled: Boolean(day),
  });
  return (
    <div className="space-y-4">
      <Input
        type="date"
        className="max-w-48"
        aria-label={msg("desk.closedDay.date")}
        max={today()}
        value={day}
        onChange={(e) => setDay(e.target.value)}
      />
      <QueryState query={register}>
        {(r) => (
          <>
            {r.holiday && <Alert>{msg("hr.attendance.holiday", { name: r.holiday })}</Alert>}
            <DataTable
              label={msg("menu.hr.attendance")}
              columns={dayColumns}
              rows={r.rows}
              rowId={(x) => x.employeeCode}
              onRowClick={(x) => openDay(x.employeeCode, r.day)}
              empty={<EmptyState title={msg("hr.employees.empty")} />}
            />
          </>
        )}
      </QueryState>
    </div>
  );
}

const count = (key: "present" | "late" | "absent" | "excused" | "leaveDays" | "hours", header: string) =>
  ({
    accessorKey: key,
    header,
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original[key]),
  }) satisfies Column<AttendanceMonthRow>;

const monthColumns: Column<AttendanceMonthRow>[] = [
  { accessorKey: "employeeName", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "employeeCode", header: msg("ledger.col.code") },
  { accessorKey: "department", header: msg("hr.department") },
  count("present", msg("hr.day.Present")),
  count("late", msg("hr.attendance.ofThemLate")),
  count("absent", msg("hr.day.Absent")),
  count("excused", msg("hr.day.Excused")),
  count("leaveDays", msg("hr.leave.days")),
  count("hours", msg("hr.hours")),
];

function Month() {
  const openDay = useOpenDay();
  const [month, setMonth] = useState(`${today().slice(0, 7)}-01`);
  const rows = useQuery({
    queryKey: ["hr", "attendance", "month", month],
    queryFn: () => attendanceApi.month(month),
    enabled: Boolean(month),
  });
  return (
    <div className="space-y-4">
      <div className="max-w-xs">
        <MonthInput value={month} onChange={setMonth} />
      </div>
      <QueryState query={rows}>
        {(all) => (
          <>
            <MonthGrid
              label={msg("hr.attendance.month")}
              first={msg("hr.employee.one")}
              month={month || today()}
              rows={all.map((r) => ({
                id: r.employeeCode,
                name: r.employeeName,
                cells: cellsOf(r.days),
                onCell: (day) => openDay(r.employeeCode, day),
              }))}
            />
            <p className="text-muted text-sm">{msg("hr.attendance.legend")}</p>
            <DataTable
              label={msg("hr.attendance.totals")}
              columns={monthColumns}
              rows={all}
              rowId={(r) => r.employeeCode}
              empty={<EmptyState title={msg("hr.employees.empty")} />}
            />
          </>
        )}
      </QueryState>
    </div>
  );
}
