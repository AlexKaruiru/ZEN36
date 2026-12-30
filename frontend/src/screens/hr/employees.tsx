"use client";

import { Plus } from "lucide-react";
import { useState } from "react";
import { ImportButton } from "@/components/import-button";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Employee } from "@/lib/api/hr/payroll";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { EmployeeDialog } from "./employee-dialog";
import { hasLeft, paths, useEmployees } from "./shared";

const columns: Column<Employee>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("hr.staffNo") },
  { accessorKey: "department", header: msg("hr.department") },
  { accessorKey: "jobTitle", header: msg("hr.jobTitle") },
  {
    accessorKey: "basicSalary",
    header: msg("hr.basic"),
    enableGlobalFilter: false,
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.basicSalary),
  },
  {
    id: "status",
    accessorFn: (e) => (hasLeft(e) ? 1 : 0),
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <EmployeeBadge employee={row.original} />,
  },
];

export function EmployeeBadge({ employee }: { employee: Employee }) {
  return hasLeft(employee) ? (
    <Badge>{msg("hr.left")}</Badge>
  ) : (
    <Badge tone="success">{msg("hr.working")}</Badge>
  );
}

const views = { working: (e: Employee) => !hasLeft(e), left: hasLeft, all: () => true };
type View = keyof typeof views;

export default function EmployeesScreen() {
  const { open } = useWorkspace();
  const canEdit = useCan("hr.employees.edit");
  const [view, setView] = useState<View>("working");
  const [adding, setAdding] = useState(false);
  const employees = useEmployees();
  return (
    <>
      <PageHeader
        title={msg("menu.hr.employees")}
        description={msg("hr.employees.intro")}
        actions={
          canEdit && (
            <>
              <ImportButton list={paths.employees} />
              <Button onClick={() => setAdding(true)}>
                <Plus aria-hidden />
                {msg("hr.employee.new")}
              </Button>
            </>
          )
        }
      />
      <QueryState query={employees}>
        {(all) => (
          <DataTable
            label={msg("menu.hr.employees")}
            columns={columns}
            rows={all.filter(views[view])}
            rowId={(e) => e.code}
            onRowClick={(e) => open(`${paths.employees}/${e.code}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`hr.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(all.length ? "records.noneInView" : "hr.employees.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <EmployeeDialog
          onClose={() => setAdding(false)}
          onSaved={(e) => open(`${paths.employees}/${e.code}`)}
        />
      )}
    </>
  );
}
