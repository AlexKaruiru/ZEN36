"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { posting, type View, ViewSelect, views } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { assetsApi, type DepreciationRun } from "@/lib/api/fa/assets";
import { formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const columns: Column<DepreciationRun>[] = [
  {
    accessorKey: "month",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row }) => formatMonth(row.original.month),
  },
  { accessorKey: "number", header: msg("ledger.col.number") },
  {
    accessorKey: "total",
    header: msg("ledger.col.total"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
  { accessorKey: "changedBy", header: msg("approval.enteredBy") },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PostingBadge record={posting(row.original)} />,
  },
];

export default function DepreciationRunsScreen() {
  const { open } = useWorkspace();
  const canRun = useCan("fa.depreciation.run");
  const [view, setView] = useState<View>("all");
  const runs = useQuery({ queryKey: ["fa", "runs"], queryFn: assetsApi.runs });
  const path = paths["depreciation-runs"];
  return (
    <>
      <PageHeader
        title={msg("menu.fa.depreciation_runs")}
        description={msg("asset.runs.intro")}
        actions={canRun && <Button onClick={() => open(`${path}/new`)}>{msg("asset.run.new")}</Button>}
      />
      <QueryState query={runs}>
        {(rows) => (
          <DataTable
            label={msg("menu.fa.depreciation_runs")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${path}/${r.id}`)}
            searchable={false}
            toolbar={<ViewSelect value={view} onChange={setView} />}
            empty={<EmptyState title={msg(view === "all" ? "asset.runs.empty" : "records.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
