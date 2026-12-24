"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { PurchaseOrder } from "@/lib/api/procurement/purchasing";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canInvoice, canReceive, isLate, OrderBadge, paths, useOrders } from "./shared";

const views = {
  all: () => true,
  pending: (o: PurchaseOrder) => o.status === "Pending",
  toReceive: canReceive,
  late: (o: PurchaseOrder) => isLate(o),
  toInvoice: canInvoice,
};
type View = keyof typeof views;

const columns: Column<PurchaseOrder>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "supplierName", header: msg("ap.party") },
  {
    accessorKey: "orderDate",
    header: msg("order.date"),
    cell: ({ row }) => formatDate(row.original.orderDate),
  },
  {
    accessorKey: "expectedDate",
    header: msg("po.expected"),
    cell: ({ row }) => row.original.expectedDate && formatDate(row.original.expectedDate),
  },
  { accessorKey: "reference", header: msg("ledger.journal.reference") },
  { accessorKey: "currencyCode", header: msg("doc.currency") },
  {
    accessorKey: "netTotal",
    header: msg("order.beforeTax"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.netTotal),
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <OrderBadge order={row.original} />,
  },
];

export default function OrdersScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("proc.orders.edit");
  const [view, setView] = useState<View>("all");
  const orders = useOrders(view === "pending" || view === "toReceive" || view === "late");
  return (
    <>
      <PageHeader
        title={msg("menu.proc.purchase_orders")}
        description={msg("po.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.orders}/new`)}>{msg("po.new")}</Button>}
      />
      <QueryState query={orders}>
        {(rows) => (
          <DataTable
            label={msg("menu.proc.purchase_orders")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(o) => o.id}
            onRowClick={(o) => open(`${paths.orders}/${o.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`po.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "po.empty" : "order.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
