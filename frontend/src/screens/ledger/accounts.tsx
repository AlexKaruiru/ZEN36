"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Badge, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { clientApi } from "@/lib/api/client";
import type { Account } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

const columns: Column<Account>[] = [
  {
    accessorKey: "code",
    header: msg("ledger.col.code"),
    cell: ({ row }) => <span className="tabular-nums">{row.original.code}</span>,
  },
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "type", header: msg("ledger.col.type") },
  {
    accessorKey: "isActive",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) =>
      row.original.isActive ? (
        <Badge tone="success">{msg("common.active")}</Badge>
      ) : (
        <Badge>{msg("common.inactive")}</Badge>
      ),
  },
];

export default function AccountsScreen() {
  const accounts = useQuery({ queryKey: ["ledger", "accounts"], queryFn: clientApi.accounts });
  return (
    <>
      <PageHeader title={msg("menu.fin.accounts")} description={msg("ledger.accounts.intro")} />
      <QueryState query={accounts}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.accounts")}
            columns={columns}
            rows={rows}
            rowId={(a) => a.id}
            empty={<EmptyState title={msg("ledger.accounts.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
