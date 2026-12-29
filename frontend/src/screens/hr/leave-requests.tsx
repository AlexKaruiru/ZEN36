"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Calendar,
  type CalendarItem,
  type Column,
  DataTable,
  EmptyState,
  type GridCell,
  MonthGrid,
  MonthInput,
  PageHeader,
  PeriodPicker,
  Tabs,
  useCalendar,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type LeaveRequest, leaveApi } from "@/lib/api/hr/leave";
import { addDays, endOfMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { LeaveDialog, leaveDates, requestColumns } from "./leave-parts";
import { paths } from "./shared";

export default function LeaveRequestsScreen() {
  const canEnter = useCan("hr.leave.manage");
  const [entering, setEntering] = useState(false);
  return (
    <>
      <PageHeader
        title={msg("menu.hr.leave")}
        description={msg("hr.leave.intro")}
        actions={canEnter && <Button onClick={() => setEntering(true)}>{msg("hr.leave.enter")}</Button>}
      />
      <Tabs
        tabs={[
          { id: "requests", label: msg("hr.leave.requests"), content: <Requests /> },
          { id: "calendar", label: msg("calendar.asCalendar"), content: <LeaveCalendar /> },
          { id: "away", label: msg("hr.leave.away"), content: <Away /> },
        ]}
      />
      {entering && <LeaveDialog forOthers onClose={() => setEntering(false)} />}
    </>
  );
}

const [number, ...rest] = requestColumns as [Column<LeaveRequest>, ...Column<LeaveRequest>[]];
const columns: Column<LeaveRequest>[] = [
  number,
  { accessorKey: "employeeName", header: msg("hr.employee.one") },
  ...rest,
];

const useRequests = (from: string, to: string) =>
  useQuery({
    queryKey: ["hr", "leave", from, to],
    queryFn: () => leaveApi.requests(from, to),
    enabled: Boolean(from && to),
    placeholderData: (before) => before, // no jumping while the month changes
  });

/** In December people already ask for January: some months back and more ahead, within the 400 days the API gives. */
export const aroundNow = (now = today()) => ({
  from: `${addDays(now, -90).slice(0, 7)}-01`,
  to: endOfMonth(addDays(now, 240)),
});

function Requests() {
  const { open } = useWorkspace();
  const [range, setRange] = useState(() => aroundNow());
  const requests = useRequests(range.from, range.to);
  return (
    <div className="space-y-4">
      <PeriodPicker value={range} onChange={setRange} />
      <QueryState query={requests}>
        {(rows) => (
          <DataTable
            label={msg("hr.leave.requests")}
            columns={columns}
            rows={rows}
            rowId={(l) => l.id}
            onRowClick={(l) => open(`${paths.leave}/${l.id}`)}
            empty={<EmptyState title={msg("hr.leave.none")} />}
          />
        )}
      </QueryState>
    </div>
  );
}

export const leaveItems = (requests: LeaveRequest[], open: (id: string) => void): CalendarItem[] =>
  requests
    .filter((l) => !l.cancelledAt && l.status !== "Rejected")
    .map((l) => ({
      id: l.id,
      title: l.employeeName,
      detail: `${l.typeName}, ${leaveDates(l)}`,
      from: l.from,
      to: l.to,
      tone: l.status === "Pending" ? "warning" : "primary",
      onOpen: () => open(l.id),
    }));

function LeaveCalendar() {
  const { open } = useWorkspace();
  const { range, props } = useCalendar();
  const requests = useRequests(range.from, range.to);
  return (
    <QueryState query={requests}>
      {(rows) => (
        <Calendar
          label={msg("hr.leave.requests")}
          items={leaveItems(rows, (id) => open(`${paths.leave}/${id}`))}
          {...props}
        />
      )}
    </QueryState>
  );
}

/** Who is away on which day of a month, waiting leave included: seen before saying yes to one more. */
function Away() {
  const [month, setMonth] = useState(`${today().slice(0, 7)}-01`);
  const requests = useRequests(month, month && endOfMonth(month));
  return (
    <div className="space-y-4">
      <div className="max-w-xs">
        <MonthInput value={month} onChange={setMonth} />
      </div>
      <QueryState query={requests}>
        {(all) => {
          const rows = awayRows(all, month);
          return rows.length ? (
            <>
              <MonthGrid
                label={msg("hr.leave.away")}
                first={msg("hr.employee.one")}
                month={month}
                rows={rows}
              />
              <p className="text-muted text-sm">{msg("hr.leave.awayLegend")}</p>
            </>
          ) : (
            <EmptyState title={msg("hr.leave.nobodyAway")} />
          );
        }}
      </QueryState>
    </div>
  );
}

const cellOf = (l: LeaveRequest): GridCell => ({
  text: l.portion < 1 ? ({ 0.25: "¼", 0.5: "½", 0.75: "¾" }[l.portion] ?? "·") : l.typeName.slice(0, 1),
  title: `${l.typeName}, ${leaveDates(l)} (${l.status})`,
  tone: l.status === "Pending" ? "warning" : "primary",
});

export function awayRows(requests: LeaveRequest[], month: string) {
  const end = endOfMonth(month);
  const people = new Map<string, { id: string; name: string; cells: Record<string, GridCell> }>();
  for (const l of requests) {
    if (l.cancelledAt || l.status === "Rejected") continue;
    const row = people.get(l.employeeCode) ?? { id: l.employeeCode, name: l.employeeName, cells: {} };
    people.set(l.employeeCode, row);
    for (let d = month; d <= end; d = addDays(d, 1)) if (l.from <= d && d <= l.to) row.cells[d] = cellOf(l);
  }
  return [...people.values()].sort((a, b) => a.name.localeCompare(b.name));
}
