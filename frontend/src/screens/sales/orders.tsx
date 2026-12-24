"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { SalesOrder } from "@/lib/api/sales/selling";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { canDeliver, canInvoice, isLate, OrderBadge, paths, useOrders } from "./shared";

const views = {
  all: () => true,
  pending: (o: SalesOrder) => o.status === "Pending",
  toDeliver: canDeliver,
  late: (o: SalesOrder) => isLate(o),
  toInvoice: canInvoice,
};
type View = keyof typeof views;

const columns: Column<SalesOrder>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "customerName", header: msg("ar.party") },
  {
    accessorKey: "orderDate",
    header: msg("order.date"),
    cell: ({ row }) => formatDate(row.original.orderDate),
  },
  {
    accessorKey: "expectedDate",
    header: msg("so.expected"),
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
  const canAdd = useCan("sales.orders.edit");
  const [view, setView] = useState<View>("all");
  const orders = useOrders(view === "pending" || view === "toDeliver" || view === "late");
  return (
    <>
      <PageHeader
        title={msg("menu.sales.sales_orders")}
        description={msg("so.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.orders}/new`)}>{msg("so.new")}</Button>}
      />
      <QueryState query={orders}>
        {(rows) => (
          <DataTable
            label={msg("menu.sales.sales_orders")}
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
                    {msg(`so.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "so.empty" : "order.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
