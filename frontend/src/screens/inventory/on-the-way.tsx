"use client";

import { useQuery } from "@tanstack/react-query";
import { useWarehouseNames } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import { Badge, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type OnTheWay, stockApi } from "@/lib/api/inventory/stock";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

const left = (t: OnTheWay) =>
  t.lines
    .filter((l) => l.left > 0)
    .map((l) => `${l.itemName}: ${formatNumber(l.left)} ${l.unit}`)
    .join(", ");

/** What left one warehouse and has not come into the other; the longest on the way at the top. */
export default function OnTheWayScreen() {
  const { open } = useWorkspace();
  const names = useWarehouseNames();
  const transfers = useQuery({ queryKey: ["inv", "on-the-way"], queryFn: stockApi.onTheWay });
  const columns: Column<OnTheWay>[] = [
    { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
    { accessorKey: "date", header: msg("way.sentOn"), cell: ({ row }) => formatDate(row.original.date) },
    {
      id: "warehouse",
      accessorFn: (t) => [t.warehouseCode, t.toWarehouseCode].map((c) => names.get(c) ?? c).join(" → "),
      header: msg("stock.warehouse"),
    },
    {
      id: "left",
      accessorFn: left,
      header: msg("way.left"),
      cell: ({ row: { original: t } }) => left(t) || <Badge tone="warning">{msg("way.allWaiting")}</Badge>,
    },
    { accessorKey: "reference", header: msg("ledger.journal.reference") },
    {
      accessorKey: "value",
      header: msg("stock.value"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.value),
    },
  ];
  return (
    <>
      <PageHeader title={msg("menu.inv.onTheWay")} description={msg("way.intro")} />
      <QueryState query={transfers}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.onTheWay")}
            columns={columns}
            rows={rows}
            rowId={(t) => t.transferId}
            onRowClick={(t) => open(`${paths.onTheWay}/${t.transferId}`)}
            empty={<EmptyState title={msg("way.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
