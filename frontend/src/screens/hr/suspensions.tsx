"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type SuspensionRow, suspensionsApi } from "@/lib/api/hr/contracts";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";
import { SuspensionBadge, SuspensionDialog } from "./suspension-parts";

const columns: Column<SuspensionRow>[] = [
  { accessorKey: "employeeName", header: msg("hr.employee.one"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "fromDate",
    header: msg("hr.suspension.from"),
    cell: ({ row }) => formatDate(row.original.fromDate),
  },
  {
    id: "to",
    accessorFn: (s) => s.endedOn ?? s.expectedUntil ?? "",
    header: msg("hr.suspension.lastDay"),
    cell: ({ row: { original: s } }) =>
      s.endedOn
        ? formatDate(s.endedOn)
        : s.expectedUntil && msg("hr.suspension.expected", { date: formatDate(s.expectedUntil) }),
  },
  {
    accessorKey: "payPercent",
    header: msg("hr.suspension.pay"),
    meta: { numeric: true },
    cell: ({ row }) => `${formatNumber(row.original.payPercent)}%`,
  },
  {
    id: "outcome",
    accessorFn: (s) => (s.outcome ? msg(`hr.suspension.outcome.${s.outcome}`) : ""),
    header: msg("hr.suspension.outcome"),
  },
  {
    id: "state",
    accessorFn: (s) => msg(`hr.suspension.state.${s.state}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <SuspensionBadge state={row.original.state} />,
  },
];

export default function SuspensionsScreen() {
  const { open } = useWorkspace();
  const manages = useCan("hr.leaving.manage");
  const [adding, setAdding] = useState(false);
  const list = useQuery({ queryKey: ["hr", "suspensions"], queryFn: suspensionsApi.list });
  return (
    <>
      <PageHeader
        title={msg("menu.hr.suspensions")}
        description={msg("hr.suspensions.intro")}
        actions={manages && <Button onClick={() => setAdding(true)}>{msg("hr.suspension.new")}</Button>}
      />
      <QueryState query={list}>
        {(rows) => (
          <DataTable
            label={msg("menu.hr.suspensions")}
            columns={columns}
            rows={rows}
            rowId={(s) => s.id}
            onRowClick={(s) => open(`${paths.suspensions}/${s.id}`)}
            empty={<EmptyState title={msg("hr.suspensions.none")} />}
          />
        )}
      </QueryState>
      {adding && <SuspensionDialog onClose={() => setAdding(false)} />}
    </>
  );
}
