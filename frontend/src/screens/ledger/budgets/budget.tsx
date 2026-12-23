"use client";

import { keepPreviousData, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ChangeApproval, changeFacts } from "@/components/approval-actions";
import { useAccounts } from "@/components/ledger/pickers";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  Facts,
  PageHeader,
  Section,
  Select,
  StatementTable,
  StatusBadge,
} from "@/components/ui";
import { useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Budget, type BudgetVsActualRow, budgetApi } from "@/lib/api/ledger/finance";
import { endOfMonth, formatMoney, formatMonth, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { monthsFrom } from "@/lib/ranges";
import { periodOf, planned } from "./budgets";
import { BudgetForm } from "./form";

export default function BudgetScreen() {
  const code = useScreenTab().params.code ?? "";
  const budget = useQuery({ queryKey: ["ledger", "budgets", code], queryFn: () => budgetApi.one(code) });
  return <QueryState query={budget}>{(b) => <BudgetPage budget={b} />}</QueryState>;
}

/** Spending more than planned is a warning; earning more is not. */
export const isOver = (row: BudgetVsActualRow) =>
  row.variance < 0 && (row.accountType === "Expense" || row.accountType === "Asset");

function BudgetPage({ budget }: { budget: Budget }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(budget.code), [setTitle, budget.code]);
  const queries = useQueryClient();
  const canEdit = useCan("fin.budgets.edit");
  const [editing, setEditing] = useState(false);
  const { data: accounts = [] } = useAccounts();
  const name = (code: string) => `${code} ${accounts.find((a) => a.code === code)?.name ?? ""}`;
  const months = monthsFrom(budget.startMonth, budget.months);

  if (editing) {
    return (
      <>
        <PageHeader
          title={msg("party.edit", { name: budget.code })}
          description={msg("approval.changeHint")}
        />
        <BudgetForm
          budget={budget}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            queries.setQueryData(["ledger", "budgets", saved.code], saved);
            queries.invalidateQueries({ queryKey: ["ledger", "budgets"] });
            setEditing(false);
          }}
        />
      </>
    );
  }
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {budget.code}
            <StatusBadge status={budget.status} />
          </span>
        }
        description={budget.name}
        actions={
          <>
            {canEdit && (
              <Button variant="secondary" onClick={() => setEditing(true)}>
                {msg("common.edit")}
              </Button>
            )}
            <ChangeApproval
              name={budget.code}
              record={budget}
              permission="fin.budgets.approve"
              effect={msg("budget.approveEffect")}
              decide={(decision, remarks) => budgetApi.decide(budget.code, decision, remarks)}
              refresh={[["ledger", "budgets"]]}
            />
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("ledger.col.period"), value: periodOf(budget) },
                {
                  label: msg("report.income"),
                  value: formatMoney(planned(budget, accounts, "Income")),
                },
                {
                  label: msg("report.expenses"),
                  value: formatMoney(planned(budget, accounts, "Expense")),
                },
                ...changeFacts(budget),
              ]}
            />
          </CardBody>
        </Card>
        <VsActual budget={budget} months={months} />
        <Section title={msg("budget.byMonth")}>
          <StatementTable
            label={msg("budget.byMonth")}
            first={msg("ledger.col.account")}
            columns={[...months.map(formatMonth), msg("ledger.col.total")]}
            parts={[
              {
                rows: budget.lines.map((l) => ({
                  id: l.accountCode,
                  name: name(l.accountCode),
                  amounts: [...l.amounts, l.total],
                })),
              },
            ]}
          />
        </Section>
      </div>
    </>
  );
}

const vsColumns: Column<BudgetVsActualRow>[] = [
  {
    id: "account",
    accessorFn: (r) => `${r.accountCode} ${r.accountName}`,
    header: msg("ledger.col.account"),
    meta: { primary: true },
  },
  { accessorKey: "accountType", header: msg("ledger.col.type") },
  ...(["budget", "actual", "variance"] as const).map(
    (key): Column<BudgetVsActualRow> => ({
      accessorKey: key,
      header: msg(`budget.col.${key}`),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original[key]),
    }),
  ),
  {
    accessorKey: "usedPercent",
    header: msg("budget.col.used"),
    meta: { numeric: true },
    cell: ({ row: { original: r } }) =>
      r.usedPercent !== null && (
        <Badge tone={isOver(r) ? "danger" : "neutral"}>{`${formatNumber(r.usedPercent)}%`}</Badge>
      ),
  },
];

function VsActual({ budget, months }: { budget: Budget; months: string[] }) {
  // Whole months only: a budget has no amounts for half a month.
  const [chosen, setChosen] = useState({ from: 0, to: months.length - 1 });
  const range = {
    from: months[chosen.from] ?? budget.startMonth,
    to: endOfMonth(months[chosen.to] ?? budget.startMonth),
  };
  const report = useQuery({
    queryKey: ["ledger", "budgets", budget.code, "vs-actual", range],
    queryFn: () => budgetApi.vsActual(budget.code, range),
    placeholderData: keepPreviousData,
  });
  const pick = (end: "from" | "to") => (
    <Select
      aria-label={msg(`common.${end}`)}
      value={chosen[end]}
      onChange={(e) => {
        const value = Number(e.target.value);
        setChosen(
          end === "from"
            ? { from: value, to: Math.max(value, chosen.to) }
            : { from: Math.min(value, chosen.from), to: value },
        );
      }}
    >
      {months.map((m, i) => (
        <option key={m} value={i}>
          {formatMonth(m)}
        </option>
      ))}
    </Select>
  );
  return (
    <Section
      title={msg("budget.vsActual")}
      actions={
        <div className="flex min-w-72 items-center gap-2">
          {pick("from")}
          <span className="text-muted text-sm">{msg("common.to").toLowerCase()}</span>
          {pick("to")}
        </div>
      }
    >
      <QueryState query={report}>
        {({ rows }) => (
          <DataTable
            label={msg("budget.vsActual")}
            columns={vsColumns}
            rows={rows}
            rowId={(r) => r.accountCode}
            searchable={rows.length > 10}
          />
        )}
      </QueryState>
    </Section>
  );
}
