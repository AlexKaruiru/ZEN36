"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { posting, type View, ViewSelect, views } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { assetsApi, type Disposal } from "@/lib/api/fa/assets";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { DisposeDialog } from "./change-dialogs";
import { paths, useAssetNames } from "./shared";

export default function DisposalsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("fa.disposals.edit");
  const [adding, setAdding] = useState(false);
  const [view, setView] = useState<View>("all");
  const names = useAssetNames();
  const disposals = useQuery({ queryKey: ["fa", "disposals"], queryFn: () => assetsApi.disposals() });
  const columns: Column<Disposal>[] = [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    {
      id: "asset",
      accessorFn: (r) => `${names.get(r.assetId) ?? ""} (${r.assetNumber})`.trim(),
      header: msg("asset.one"),
    },
    {
      accessorKey: "disposalDate",
      header: msg("ledger.journal.date"),
      enableGlobalFilter: false,
      cell: ({ row }) => formatDate(row.original.disposalDate),
    },
    { accessorKey: "reason", header: msg("approval.reason") },
    {
      accessorKey: "proceeds",
      header: msg("asset.proceeds"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.proceeds),
    },
    {
      accessorKey: "gainOrLoss",
      header: msg("asset.gainOrLoss"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => row.original.gainOrLoss !== null && formatMoney(row.original.gainOrLoss),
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
        title={msg("menu.fa.disposals")}
        description={msg("asset.disposals.intro")}
        actions={
          canAdd && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("asset.dispose")}
            </Button>
          )
        }
      />
      <QueryState query={disposals}>
        {(rows) => (
          <DataTable
            label={msg("menu.fa.disposals")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`${paths.disposals}/${r.id}`)}
            toolbar={<ViewSelect value={view} onChange={setView} />}
            empty={
              <EmptyState title={msg(view === "all" ? "asset.disposals.empty" : "records.noneInView")} />
            }
          />
        )}
      </QueryState>
      {adding && <DisposeDialog onClose={() => setAdding(false)} />}
    </>
  );
}
