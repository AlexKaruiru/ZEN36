"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Tabs } from "@/components/ui";
import { ViewSelect } from "@/components/view-select";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { contractsApi, type StaffContract, type StaffContracts } from "@/lib/api/hr/contracts";
import { addDays, formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ContractTemplates, templatesQuery } from "./contract-files";
import { ContractDialog, contractColumns, onProbation } from "./contract-parts";
import { paths } from "./shared";

const views = ["current", "ending", "over", "probation", "unsigned", "all"] as const;
type View = (typeof views)[number];

function shows(view: View, c: StaffContract, remindDays: number): boolean {
  if (view === "all") return true;
  if (view === "over") return c.stillHere;
  if (view === "unsigned") return c.files.length === 0 && (c.state === "Running" || c.state === "Coming");
  if (view === "probation") return onProbation(c) && c.state === "Running";
  if (c.state !== "Running" && (view === "ending" || c.state !== "Coming")) return false;
  return view === "current" || (c.isLatest && c.endsOn !== null && c.endsOn <= addDays(today(), remindDays));
}

const columns: Column<StaffContract>[] = [
  { accessorKey: "employeeName", header: msg("hr.employee.one"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  ...contractColumns,
];

type Without = StaffContracts["without"][number];
const withoutColumns: Column<Without>[] = [
  { accessorKey: "employeeName", header: msg("hr.employee.one"), meta: { primary: true } },
  { accessorKey: "employeeCode", header: msg("hr.staffNo") },
  { accessorKey: "hireDate", header: msg("hr.hired"), cell: ({ row }) => formatDate(row.original.hireDate) },
];

export default function StaffContractsScreen() {
  const { open } = useWorkspace();
  const canEdit = useCan("hr.employees.edit");
  const [view, setView] = useState<View>("current");
  const [adding, setAdding] = useState(false);
  const contracts = useQuery({ queryKey: ["hr", "contracts"], queryFn: contractsApi.list });
  const templates = useQuery(templatesQuery);
  const openPerson = (c: { employeeCode: string }) =>
    open(`${paths.employees}/${encodeURIComponent(c.employeeCode)}`);
  return (
    <>
      <PageHeader
        title={msg("menu.hr.contracts")}
        description={msg("hr.contracts.intro")}
        actions={canEdit && <Button onClick={() => setAdding(true)}>{msg("hr.contract.new")}</Button>}
      />
      <QueryState query={contracts}>
        {({ contracts: all, without, remindDays }) => (
          <Tabs
            tabs={[
              {
                id: "contracts",
                label: msg("menu.hr.contracts"),
                content: (
                  <DataTable
                    label={msg("menu.hr.contracts")}
                    columns={columns}
                    rows={all.filter((c) => shows(view, c, remindDays))}
                    rowId={(c) => c.id}
                    onRowClick={openPerson}
                    toolbar={
                      <ViewSelect
                        views={[...views]}
                        text={(v) => msg(`hr.contracts.view.${v}`, { days: remindDays })}
                        value={view}
                        onChange={setView}
                      />
                    }
                    empty={<EmptyState title={msg("hr.contracts.none")} />}
                  />
                ),
              },
              {
                id: "without",
                label: msg("hr.contracts.without", { count: without.length }),
                content: (
                  <DataTable
                    label={msg("hr.contracts.without", { count: without.length })}
                    columns={withoutColumns}
                    rows={without}
                    rowId={(p) => p.employeeCode}
                    onRowClick={openPerson}
                    empty={<EmptyState title={msg("hr.contracts.everybody")} />}
                  />
                ),
              },
              {
                id: "templates",
                label: msg("hr.templates", { count: templates.data?.length ?? 0 }),
                content: <ContractTemplates />,
              },
            ]}
          />
        )}
      </QueryState>
      {adding && <ContractDialog onClose={() => setAdding(false)} />}
    </>
  );
}
