"use client";

import { useState } from "react";
import { useBankAccounts } from "@/components/ledger/bank";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { BankAccount } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";
import { BankAccountDialog } from "./account-dialog";

export default function BankAccountsScreen() {
  const { open } = useWorkspace();
  const banks = useBankAccounts();
  const { data: accounts = [] } = useAccounts();
  const names = new Map(accounts.map((a) => [a.code, a.name]));
  const canEdit = useCan("fin.bank.edit");
  const [adding, setAdding] = useState(false);
  const show = (b: BankAccount) => open(`/ledger/bank/accounts/${b.code}`);

  const columns: Column<BankAccount>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    { accessorKey: "bankName", header: msg("bank.bankName") },
    { accessorKey: "accountNumberLast4", header: msg("bank.last4") },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      id: "gl",
      accessorFn: (b) => `${b.glAccountCode} ${names.get(b.glAccountCode) ?? ""}`,
      header: msg("bank.glAccount"),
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
        title={msg("menu.fin.bank_accounts")}
        description={msg("bank.accounts.intro")}
        actions={canEdit && <Button onClick={() => setAdding(true)}>{msg("bank.newAccount")}</Button>}
      />
      <QueryState query={banks}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.bank_accounts")}
            columns={columns}
            rows={rows}
            rowId={(b) => b.id}
            onRowClick={show}
            empty={<EmptyState title={msg("bank.accounts.empty")} />}
          />
        )}
      </QueryState>
      {adding && <BankAccountDialog onClose={() => setAdding(false)} onSaved={show} />}
    </>
  );
}
