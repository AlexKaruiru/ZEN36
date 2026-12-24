"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { StockAccountSelect, useWarehouseNames, WarehouseSelect } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  toast,
} from "@/components/ui";
import { posApi, type Till } from "@/lib/api/pos/pos";
import { msg } from "@/lib/i18n/msg";
import { useTills } from "./shared";

export default function TillsScreen() {
  const tills = useTills();
  const warehouses = useWarehouseNames();
  const [doing, setDoing] = useState<"add" | Till | null>(null);
  const close = () => setDoing(null);
  const columns: Column<Till>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      accessorKey: "warehouseCode",
      header: msg("till.sellsFrom"),
      cell: ({ row }) => warehouses.get(row.original.warehouseCode) ?? row.original.warehouseCode,
    },
    { accessorKey: "cashAccountCode", header: msg("till.cashAccount") },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => (
        <span className="flex gap-2">
          <ActiveBadge isActive={row.original.isActive} />
          {row.original.openShiftId && <Badge tone="primary">{msg("till.inUse")}</Badge>}
        </span>
      ),
    },
    {
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: till } }) => (
        <Button variant="secondary" size="sm" onClick={() => setDoing(till)}>
          {msg(till.isActive ? "common.deactivate" : "common.activate")}
          <span className="sr-only"> {till.name}</span>
        </Button>
      ),
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.pos.tills")}
        description={msg("till.intro")}
        actions={<Button onClick={() => setDoing("add")}>{msg("till.new")}</Button>}
      />
      <QueryState query={tills}>
        {(rows) => (
          <DataTable
            label={msg("menu.pos.tills")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.code}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("till.empty.setup")} />}
          />
        )}
      </QueryState>
      {doing === "add" && <NewTill onClose={close} />}
      {doing && doing !== "add" && (
        <SetActiveDialog
          record={doing}
          effect={msg(doing.isActive ? "till.deactivateBody" : "till.activateBody")}
          action={(isActive) => posApi.setTillActive(doing.code, isActive)}
          refresh={[["pos"]]}
          onClose={close}
        />
      )}
    </>
  );
}

function NewTill({ onClose }: { onClose: () => void }) {
  const [name, setName] = useState("");
  const [code, setCode] = useState("");
  const [warehouseCode, setWarehouse] = useState("");
  const [cashAccountCode, setAccount] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("till.new")}
      submitLabel={msg("till.save")}
      disabled={!warehouseCode || !cashAccountCode}
      action={() =>
        posApi.createTill({ code: code.trim(), name: name.trim(), warehouseCode, cashAccountCode })
      }
      refresh={[["pos"]]}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
        <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value.toUpperCase())} />
      </Field>
      <Field label={msg("till.sellsFrom")} required hint={msg("till.sellsFromHint")}>
        <WarehouseSelect value={warehouseCode} onChange={setWarehouse} />
      </Field>
      <Field label={msg("till.cashAccount")} required hint={msg("till.cashAccountHint")}>
        <StockAccountSelect type={["Asset"]} value={cashAccountCode} onChange={setAccount} />
      </Field>
    </ActionDialog>
  );
}
