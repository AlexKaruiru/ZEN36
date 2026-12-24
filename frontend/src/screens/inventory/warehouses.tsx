"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { useWarehouses } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, Field, Input, PageHeader, toast } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { stockApi, type Warehouse } from "@/lib/api/inventory/stock";
import { msg } from "@/lib/i18n/msg";

type Doing = { what: "add" } | { what: "edit" | "active"; warehouse: Warehouse };

export default function WarehousesScreen() {
  const warehouses = useWarehouses();
  const canEdit = useCan("inv.setup.edit");
  const [doing, setDoing] = useState<Doing | null>(null);
  const columns: Column<Warehouse>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
  ];
  if (canEdit) {
    columns.push({
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: warehouse } }) => (
        <span className="flex flex-wrap gap-2 max-sm:justify-end">
          <Button variant="secondary" size="sm" onClick={() => setDoing({ what: "edit", warehouse })}>
            {msg("common.edit")}
            <span className="sr-only"> {warehouse.name}</span>
          </Button>
          <Button variant="secondary" size="sm" onClick={() => setDoing({ what: "active", warehouse })}>
            {msg(warehouse.isActive ? "common.deactivate" : "common.activate")}
            <span className="sr-only"> {warehouse.name}</span>
          </Button>
        </span>
      ),
    });
  }
  const close = () => setDoing(null);
  return (
    <>
      <PageHeader
        title={msg("menu.inv.warehouses")}
        description={msg("warehouse.intro")}
        actions={canEdit && <Button onClick={() => setDoing({ what: "add" })}>{msg("warehouse.new")}</Button>}
      />
      <QueryState query={warehouses}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.warehouses")}
            columns={columns}
            rows={rows}
            rowId={(w) => w.id}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("warehouse.empty")} />}
          />
        )}
      </QueryState>
      {doing?.what === "add" && <WarehouseDialog onClose={close} />}
      {doing?.what === "edit" && <WarehouseDialog warehouse={doing.warehouse} onClose={close} />}
      {doing?.what === "active" && (
        <SetActiveDialog
          record={doing.warehouse}
          effect={msg(doing.warehouse.isActive ? "warehouse.deactivateBody" : "warehouse.activateBody")}
          action={(isActive) =>
            stockApi.updateWarehouse(doing.warehouse.code, { name: doing.warehouse.name, isActive })
          }
          refresh={[["inv"]]}
          onClose={close}
        />
      )}
    </>
  );
}

function WarehouseDialog({ warehouse, onClose }: { warehouse?: Warehouse; onClose: () => void }) {
  const [name, setName] = useState(warehouse?.name ?? "");
  const [code, setCode] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={warehouse ? msg("party.edit", { name: warehouse.name }) : msg("warehouse.new")}
      submitLabel={msg("warehouse.save")}
      action={() =>
        warehouse
          ? stockApi.updateWarehouse(warehouse.code, { name: name.trim(), isActive: warehouse.isActive })
          : stockApi.createWarehouse({ code: code.trim(), name: name.trim() })
      }
      refresh={[["inv"]]}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      {!warehouse && (
        <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
          <Input value={code} maxLength={30} onChange={(e) => setCode(e.target.value.toUpperCase())} />
        </Field>
      )}
    </ActionDialog>
  );
}
