"use client";

import { type Column, DataTable } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { DepreciationPreview } from "@/lib/api/fa/assets";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, useAccountLabel, useAssetNames } from "./shared";

type Line = DepreciationPreview["lines"][number];

/** What each asset loses in a run, before and after it is saved. */
export function RunLines({ lines }: { lines: Line[] }) {
  const { open } = useWorkspace();
  const names = useAssetNames();
  const account = useAccountLabel();
  const columns: Column<Line>[] = [
    {
      id: "name",
      accessorFn: (l) => names.get(l.assetId) ?? l.assetNumber,
      header: msg("asset.one"),
      meta: { primary: true },
    },
    { accessorKey: "assetNumber", header: msg("ledger.col.number") },
    { id: "expense", accessorFn: (l) => account(l.expenseAccountCode), header: msg("asset.expenseAccount") },
    {
      accessorKey: "amount",
      header: msg("asset.charge"),
      enableGlobalFilter: false,
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
  ];
  return (
    <DataTable
      label={msg("asset.run.lines")}
      columns={columns}
      rows={lines}
      rowId={(l) => l.assetId}
      onRowClick={(l) => open(`${paths.assets}/${l.assetId}`)}
      searchable={lines.length > 10}
    />
  );
}
