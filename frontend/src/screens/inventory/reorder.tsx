"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type ReorderRow, stockApi } from "@/lib/api/inventory/stock";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const quantity = (key: "onHand" | "reorderLevel", header: string): Column<ReorderRow> => ({
  accessorKey: key,
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatNumber(row.original[key]),
});
const columns: Column<ReorderRow>[] = [
  { accessorKey: "itemName", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "itemCode", header: msg("ledger.col.code") },
  quantity("onHand", msg("stock.onHand")),
  quantity("reorderLevel", msg("stock.reorderLevel")),
  { accessorKey: "unit", header: msg("stock.unit") },
];

export default function ReorderScreen() {
  const { open } = useWorkspace();
  const canOrder = useCan("proc.orders.edit");
  const reorder = useQuery({ queryKey: ["inv", "reorder"], queryFn: stockApi.reorder });
  return (
    <>
      <PageHeader
        title={msg("menu.inv.reorder")}
        description={msg("reorder.intro")}
        actions={
          canOrder && <Button onClick={() => open("/proc/purchase-orders/new")}>{msg("po.new")}</Button>
        }
      />
      <QueryState query={reorder}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.reorder")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.itemCode}
            onRowClick={(r) => open(`${paths.items}/${encodeURIComponent(r.itemCode)}`)}
            empty={<EmptyState title={msg("reorder.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
