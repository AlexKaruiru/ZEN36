"use client";

import { useQuery } from "@tanstack/react-query";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, StatusBadge } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Budget, budgetApi } from "@/lib/api/ledger/finance";
import type { Account, AccountType } from "@/lib/api/types";
import { formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { addMonths } from "@/lib/ranges";
import { sumOf } from "./draft";

/** Income and expenses apart: the budget's own total adds the two up, which says nothing. */
export const planned = (budget: Budget, accounts: Account[], type: AccountType) =>
  sumOf(
    budget.lines
      .filter((l) => accounts.find((a) => a.code === l.accountCode)?.type === type)
      .map((l) => l.total),
  );

export const periodOf = (b: Budget) =>
  b.months === 1
    ? formatMonth(b.startMonth)
    : `${formatMonth(b.startMonth)} \u2013 ${formatMonth(addMonths(b.startMonth, b.months - 1))}`;

export default function BudgetsScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("fin.budgets.edit");
  const budgets = useQuery({ queryKey: ["ledger", "budgets"], queryFn: budgetApi.list });
  const { data: accounts = [] } = useAccounts();
  const amount = (type: AccountType, header: string): Column<Budget> => ({
    id: type,
    accessorFn: (b) => planned(b, accounts, type),
    header,
    meta: { numeric: true },
    enableGlobalFilter: false,
    cell: ({ row }) => formatMoney(planned(row.original, accounts, type)),
  });
  const columns: Column<Budget>[] = [
    { accessorKey: "code", header: msg("ledger.col.code"), meta: { primary: true } },
    { accessorKey: "name", header: msg("ledger.col.name") },
    {
      accessorKey: "startMonth",
      header: msg("ledger.col.period"),
      cell: ({ row }) => periodOf(row.original),
    },
    amount("Income", msg("report.income")),
    amount("Expense", msg("report.expenses")),
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.fin.budgets")}
        description={msg("budget.intro")}
        actions={canAdd && <Button onClick={() => open("/ledger/budgets/new")}>{msg("budget.new")}</Button>}
      />
      <QueryState query={budgets}>
        {(rows) => (
          <DataTable
            label={msg("menu.fin.budgets")}
            columns={columns}
            rows={rows}
            rowId={(b) => b.id}
            onRowClick={(b) => open(`/ledger/budgets/${b.code}`)}
            empty={<EmptyState title={msg("budget.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
