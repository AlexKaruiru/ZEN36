"use client";

import { useState } from "react";
import { posting, type View, ViewSelect, views } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { PayrollRun } from "@/lib/api/hr/payroll";
import { formatDate, formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, useRuns } from "./shared";

const columns: Column<PayrollRun>[] = [
  {
    accessorKey: "period",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row: { original: r } }) => (
      <span className="flex items-center gap-2">
        {formatMonth(r.period)}
        {r.departureId && <Badge>{msg("hr.leaving.finalPay")}</Badge>}
      </span>
    ),
  },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "payDate",
    header: msg("pay.payDate"),
    cell: ({ row }) => formatDate(row.original.payDate),
  },
  {
    accessorKey: "grossTotal",
    header: msg("pay.gross"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.grossTotal),
  },
  {
    accessorKey: "netTotal",
    header: msg("pay.net"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.netTotal),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PostingBadge record={posting(row.original)} />,
  },
];

export default function PayrollRunsScreen() {
  const { open } = useWorkspace();
  const canRun = useCan("hr.payroll.run");
  const [view, setView] = useState<View>("all");
  const runs = useRuns();
  return (
    <>
      <PageHeader
        title={msg("menu.hr.payroll_runs")}
        description={msg("pay.runs.intro")}
        actions={canRun && <Button onClick={() => open(`${paths.runs}/new`)}>{msg("pay.run.new")}</Button>}
      />
      <QueryState query={runs}>
        {(rows) => (
          <DataTable
            label={msg("menu.hr.payroll_runs")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.runs}/${r.id}`)}
            searchable={false}
            toolbar={<ViewSelect value={view} onChange={setView} />}
            empty={<EmptyState title={msg(view === "all" ? "pay.runs.empty" : "records.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
