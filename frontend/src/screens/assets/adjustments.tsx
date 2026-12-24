"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { posting, type View, ViewSelect, views } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Adjustment, assetsApi } from "@/lib/api/fa/assets";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AdjustDialog } from "./change-dialogs";
import { paths, useAssetNames } from "./shared";

export default function AdjustmentsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("fa.adjustments.edit");
  const [adding, setAdding] = useState(false);
  const [view, setView] = useState<View>("all");
  const names = useAssetNames();
  const adjustments = useQuery({ queryKey: ["fa", "adjustments"], queryFn: () => assetsApi.adjustments() });
  const columns: Column<Adjustment>[] = [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    {
      id: "asset",
      accessorFn: (r) => `${names.get(r.assetId) ?? ""} (${r.assetNumber})`.trim(),
      header: msg("asset.one"),
    },
    { id: "kind", accessorFn: (a) => msg(`asset.kind.${a.kind}`), header: msg("asset.kind") },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      enableGlobalFilter: false,
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "reason", header: msg("approval.reason") },
    {
      accessorKey: "amount",
      header: msg("doc.amount"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <PostingBadge record={posting(row.original)} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.fa.adjustments")}
        description={msg("asset.adjustments.intro")}
        actions={
          canAdd && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("asset.change")}
            </Button>
          )
        }
      />
      <QueryState query={adjustments}>
        {(rows) => (
          <DataTable
            label={msg("menu.fa.adjustments")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.adjustments}/${r.id}`)}
            toolbar={<ViewSelect value={view} onChange={setView} />}
            empty={
              <EmptyState title={msg(view === "all" ? "asset.adjustments.empty" : "records.noneInView")} />
            }
          />
        )}
      </QueryState>
      {adding && <AdjustDialog onClose={() => setAdding(false)} />}
    </>
  );
}
