"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge, SetActiveDialog } from "@/components/active-status";
import { StockAccountSelect } from "@/components/inventory/pickers";
import { QueryState } from "@/components/query-state";
import {
  AmountInput,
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
import { type CashDirection, type CashReason, posApi } from "@/lib/api/pos/pos";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useCashReasons } from "./cash-movements";

export default function CashReasonsScreen() {
  const reasons = useCashReasons();
  const [doing, setDoing] = useState<"add" | CashReason | null>(null);
  const close = () => setDoing(null);
  const columns: Column<CashReason>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      accessorKey: "direction",
      header: msg("cash.direction"),
      cell: ({ row }) => msg(`cash.direction.${row.original.direction}`),
    },
    { accessorKey: "accountCode", header: msg("method.account") },
    {
      accessorKey: "limit",
      header: msg("cash.limit"),
      meta: { numeric: true },
      cell: ({ row: { original: r } }) => (r.limit === null ? msg("cash.noLimit") : formatMoney(r.limit)),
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
      cell: ({ row: { original: reason } }) => (
        <Button variant="secondary" size="sm" onClick={() => setDoing(reason)}>
          {msg(reason.isActive ? "common.deactivate" : "common.activate")}
          <span className="sr-only"> {reason.name}</span>
        </Button>
      ),
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.pos.cash_reasons")}
        description={msg("cash.reasonsIntro")}
        actions={<Button onClick={() => setDoing("add")}>{msg("cash.newReason")}</Button>}
      />
      <QueryState query={reasons}>
        {(rows) => (
          <DataTable
            label={msg("menu.pos.cash_reasons")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.code}
            searchable={rows.length > 10}
            empty={<EmptyState title={msg("cash.noReasons")} />}
          />
        )}
      </QueryState>
      {doing === "add" && <NewReason onClose={close} />}
      {doing && doing !== "add" && (
        <SetActiveDialog
          record={doing}
          effect={msg(doing.isActive ? "cash.deactivateBody" : "method.activateBody")}
          action={(isActive) => posApi.setCashReasonActive(doing.code, isActive)}
          refresh={[["pos"]]}
          onClose={close}
        />
      )}
    </>
  );
}

function NewReason({ onClose }: { onClose: () => void }) {
  const [name, setName] = useState("");
  const [code, setCode] = useState("");
  const [direction, setDirection] = useState<CashDirection>("Out");
  const [accountCode, setAccount] = useState("");
  const [limit, setLimit] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("cash.newReason")}
      submitLabel={msg("cash.saveReason")}
      disabled={!accountCode || (limit.trim() !== "" && !(parseAmount(limit) > 0))}
      action={() =>
        posApi.createCashReason({
          code: code.trim(),
          name: name.trim(),
          direction,
          accountCode,
          limit: limit.trim() ? parseAmount(limit) : null,
        })
      }
      refresh={[["pos"]]}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required hint={msg("cash.nameHint")}>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
        <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value.toUpperCase())} />
      </Field>
      <Field label={msg("cash.direction")} required>
        <Select value={direction} onChange={(e) => setDirection(e.target.value as CashDirection)}>
          <option value="Out">{msg("cash.direction.Out")}</option>
          <option value="In">{msg("cash.direction.In")}</option>
        </Select>
      </Field>
      <Field label={msg("method.account")} required hint={msg("cash.accountHint")}>
        <StockAccountSelect
          type={["Asset", "Expense", "Liability", "Equity", "Income"]}
          value={accountCode}
          onChange={setAccount}
        />
      </Field>
      <Field label={msg("cash.limit")} hint={msg("cash.limitHint")}>
        <AmountInput value={limit} onChange={(e) => setLimit(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
