"use client";

import { useQuery } from "@tanstack/react-query";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type LandedCost, purchasingApi } from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const columns: Column<LandedCost>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  {
    accessorKey: "date",
    header: msg("ledger.journal.date"),
    cell: ({ row }) => formatDate(row.original.date),
  },
  { accessorKey: "reference", header: msg("ledger.journal.reference") },
  {
    id: "receipts",
    accessorFn: (c) => c.receipts.map((r) => r.receiptNumber).join(", "),
    header: msg("menu.proc.goods_receipts"),
  },
  { accessorKey: "warehouseCode", header: msg("stock.warehouse") },
  {
    accessorKey: "total",
    header: msg("ledger.col.total"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <PostingBadge record={row.original} done={msg("landed.done")} />,
  },
];

export default function LandedCostsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("proc.receipts.edit");
  const all = useQuery({ queryKey: ["proc", "landed-costs"], queryFn: purchasingApi.landedCosts });
  return (
    <>
      <PageHeader
        title={msg("menu.proc.landed_costs")}
        description={msg("landed.intro")}
        actions={
          canAdd && <Button onClick={() => open(`${paths.landedCosts}/new`)}>{msg("landed.new")}</Button>
        }
      />
      <QueryState query={all}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.landed_costs")}
            columns={columns}
            rows={rows}
            rowId={(c) => c.id}
            onRowClick={(c) => open(`${paths.landedCosts}/${c.id}`)}
            empty={<EmptyState title={msg("landed.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
