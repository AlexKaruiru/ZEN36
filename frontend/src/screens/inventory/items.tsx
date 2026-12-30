"use client";

import { useState } from "react";
import { ImportButton } from "@/components/import-button";
import { useBalances, useItems } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Item } from "@/lib/api/inventory/stock";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ItemDialog } from "./item-dialog";
import { paths } from "./shared";

export default function ItemsScreen() {
  const { open } = useWorkspace();
  const items = useItems();
  const { data: balances } = useBalances();
  const canEdit = useCan("inv.setup.edit");
  const [adding, setAdding] = useState(false);
  const show = (i: Item) => open(`${paths.items}/${encodeURIComponent(i.code)}`);

  const onHand = new Map<string, number>();
  for (const b of balances ?? []) onHand.set(b.itemCode, (onHand.get(b.itemCode) ?? 0) + b.quantity);
  const columns: Column<Item>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      id: "onHand",
      accessorFn: (i) => onHand.get(i.code) ?? 0,
      header: msg("stock.onHand"),
      meta: { numeric: true },
      cell: ({ row }) => balances && formatNumber(onHand.get(row.original.code) ?? 0),
    },
    { accessorKey: "unit", header: msg("stock.unit") },
    {
      accessorKey: "reorderLevel",
      header: msg("stock.reorderLevel"),
      meta: { numeric: true },
      cell: ({ row }) => row.original.reorderLevel !== null && formatNumber(row.original.reorderLevel),
    },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => (
        <Badge tone={row.original.isActive ? "success" : "neutral"}>
          {msg(row.original.isActive ? "common.active" : "common.inactive")}
        </Badge>
      ),
    },
  ];

  return (
    <>
      <PageHeader
        title={msg("menu.inv.items")}
        description={msg("item.intro")}
        actions={
          canEdit && (
            <>
              <ImportButton list={paths.items} />
              <Button onClick={() => setAdding(true)}>{msg("item.new")}</Button>
            </>
          )
        }
      />
      <QueryState query={items}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.items")}
            columns={columns}
            rows={rows}
            rowId={(i) => i.id}
            onRowClick={show}
            empty={<EmptyState title={msg("item.empty")} />}
          />
        )}
      </QueryState>
      {adding && <ItemDialog onClose={() => setAdding(false)} onSaved={show} />}
    </>
  );
}
