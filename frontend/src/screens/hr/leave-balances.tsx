"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, toast, YearSelect } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type EmployeeLeave, leaveApi } from "@/lib/api/hr/leave";
import { formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, refresh } from "./shared";

/** A column for each kind of leave with a limit: the days left of it. */
export function balanceColumnsOf(rows: EmployeeLeave[]): Column<EmployeeLeave>[] {
  const types = new Map(
    rows.flatMap((r) => r.balances.filter((b) => b.left !== null).map((b) => [b.typeCode, b.typeName])),
  );
  return [
    { accessorKey: "employeeName", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "employeeCode", header: msg("ledger.col.code") },
    { accessorKey: "department", header: msg("hr.department") },
    ...[...types].map(([code, name]) => ({
      id: code,
      header: name,
      accessorFn: (r: EmployeeLeave) => r.balances.find((b) => b.typeCode === code)?.left,
      meta: { numeric: true },
      cell: ({ getValue }: { getValue: () => unknown }) => {
        const left = getValue();
        return typeof left === "number" ? formatNumber(left) : "";
      },
    })),
  ];
}

export default function LeaveBalancesScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("hr.leave.manage");
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const [carrying, setCarrying] = useState(false);
  const balances = useQuery({ queryKey: ["hr", "balances", year], queryFn: () => leaveApi.balances(year) });
  return (
    <>
      <PageHeader
        title={msg("menu.hr.leave_balances")}
        description={msg("hr.balances.intro")}
        actions={
          <>
            <YearSelect value={year} onChange={setYear} ahead />
            {canManage && (
              <Button variant="secondary" onClick={() => setCarrying(true)}>
                {msg("hr.carryOver")}
              </Button>
            )}
          </>
        }
      />
      <QueryState query={balances}>
        {(rows) => (
          <DataTable
            label={msg("menu.hr.leave_balances")}
            columns={balanceColumnsOf(rows)}
            rows={rows}
            rowId={(r) => r.employeeCode}
            onRowClick={(r) => open(`${paths.balances}/${encodeURIComponent(r.employeeCode)}`)}
            empty={<EmptyState title={msg("hr.employees.empty")} />}
          />
        )}
      </QueryState>
      <ActionDialog
        open={carrying}
        onClose={() => setCarrying(false)}
        title={msg("hr.carryOver.title", { year, next: year + 1 })}
        description={msg("hr.carryOver.body")}
        submitLabel={msg("hr.carryOver")}
        action={() => leaveApi.carryOver(year)}
        refresh={refresh}
        onDone={(r) =>
          toast.success(msg("hr.carryOver.done", { employees: r.employees, days: formatNumber(r.days) }))
        }
      />
    </>
  );
}
