"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { StockAccountSelect } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import {
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  toast,
} from "@/components/ui";
import { type PaymentKind, type PaymentMethod, posApi } from "@/lib/api/pos/pos";
import { msg } from "@/lib/i18n/msg";
import { useMethods } from "./shared";

const kinds: PaymentKind[] = ["Cash", "Card", "Mobile", "Voucher", "Other"];

export default function PaymentMethodsScreen() {
  const methods = useMethods();
  const [doing, setDoing] = useState<"add" | PaymentMethod | null>(null);
  const close = () => setDoing(null);
  const columns: Column<PaymentMethod>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      accessorKey: "kind",
      header: msg("ledger.col.type"),
      cell: ({ row }) => msg(`method.kind.${row.original.kind}`),
    },
    {
      accessorKey: "accountCode",
      header: msg("method.account"),
      cell: ({ row }) => row.original.accountCode ?? msg("method.tillAccount"),
    },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      enableGlobalFilter: false,
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
    {
      id: "action",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: method } }) => (
        <Button variant="secondary" size="sm" onClick={() => setDoing(method)}>
          {msg(method.isActive ? "common.deactivate" : "common.activate")}
          <span className="sr-only"> {method.name}</span>
        </Button>
      ),
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.pos.payment_methods")}
        description={msg("method.intro")}
        actions={<Button onClick={() => setDoing("add")}>{msg("method.new")}</Button>}
      />
      <QueryState query={methods}>
        {(rows) => (
          <DataTable
            label={msg("menu.pos.payment_methods")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.code}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("method.empty")} />}
          />
        )}
      </QueryState>
      {doing === "add" && <NewMethod onClose={close} />}
      {doing && doing !== "add" && (
        <SetActiveDialog
          record={doing}
          effect={msg(doing.isActive ? "method.deactivateBody" : "method.activateBody")}
          action={(isActive) => posApi.setMethodActive(doing.code, isActive)}
          refresh={[["pos"]]}
          onClose={close}
        />
      )}
    </>
  );
}

function NewMethod({ onClose }: { onClose: () => void }) {
  const [name, setName] = useState("");
  const [code, setCode] = useState("");
  const [kind, setKind] = useState<PaymentKind>("Mobile");
  const [accountCode, setAccount] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("method.new")}
      submitLabel={msg("method.save")}
      disabled={kind !== "Cash" && !accountCode}
      action={() =>
        posApi.createMethod({
          code: code.trim(),
          name: name.trim(),
          kind,
          accountCode: kind === "Cash" ? null : accountCode,
        })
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
      <Field label={msg("ledger.col.type")} required>
        <Select value={kind} onChange={(e) => setKind(e.target.value as PaymentKind)}>
          {kinds.map((k) => (
            <option key={k} value={k}>
              {msg(`method.kind.${k}`)}
            </option>
          ))}
        </Select>
      </Field>
      {kind !== "Cash" && (
        <Field label={msg("method.account")} required hint={msg("method.accountHint")}>
          <StockAccountSelect type={["Asset"]} value={accountCode} onChange={setAccount} />
        </Field>
      )}
    </ActionDialog>
  );
}
