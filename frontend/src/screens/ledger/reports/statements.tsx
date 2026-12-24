"use client";

import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  type DateRangeValue,
  EmptyState,
  Field,
  Input,
  PageHeader,
  PeriodPicker,
  StatementTable,
} from "@/components/ui";
import { reportsApi, type StatementRow } from "@/lib/api/ledger/finance";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { rangeOf } from "@/lib/ranges";

const named = (row: { accountCode: string; accountName: string }) => ({
  id: row.accountCode,
  name: `${row.accountCode} ${row.accountName}`,
});
/** Without a first day: everything up to the last. */
const days = ({ from, to }: DateRangeValue) => [from, to].filter(Boolean).map(formatDate).join(" – ");
const lines = (rows: StatementRow[]) => rows.map((r) => ({ ...named(r), amounts: [r.amount] }));

export function TrialBalance() {
  const [range, setRange] = useState<DateRangeValue>(() => rangeOf("toDate"));
  const report = useQuery({
    queryKey: ["ledger", "reports", "trial-balance", range],
    queryFn: () => reportsApi.trialBalance(range),
    placeholderData: keepPreviousData,
  });
  const label = msg("menu.fin.reports_trial_balance");
  return (
    <>
      <PageHeader
        title={label}
        description={msg(range.from ? "report.tb.movements" : "report.tb.balances")}
        actions={
          <PeriodPicker
            value={range}
            onChange={setRange}
            presets={["toDate", "thisMonth", "lastMonth", "thisYear", "lastYear"]}
          />
        }
      />
      <QueryState query={report}>
        {(tb) => (
          <div className="space-y-4">
            {tb.totalDebit !== tb.totalCredit && <Alert tone="danger">{msg("report.tb.unequal")}</Alert>}
            {tb.rows.length === 0 ? (
              <EmptyState title={msg("report.empty")} />
            ) : (
              <StatementTable
                label={label}
                period={days(range)}
                first={msg("ledger.col.account")}
                columns={[msg("ledger.col.debit"), msg("ledger.col.credit")]}
                parts={[
                  {
                    rows: tb.rows.map((r) => ({ ...named(r), amounts: [r.debit || null, r.credit || null] })),
                    total: { label: msg("ledger.col.total"), amounts: [tb.totalDebit, tb.totalCredit] },
                  },
                ]}
              />
            )}
          </div>
        )}
      </QueryState>
    </>
  );
}

export function ProfitAndLoss() {
  const [range, setRange] = useState<DateRangeValue>(() => rangeOf("thisYear"));
  const report = useQuery({
    queryKey: ["ledger", "reports", "profit-and-loss", range],
    queryFn: () => reportsApi.profitAndLoss(range),
    placeholderData: keepPreviousData,
  });
  const label = msg("menu.fin.reports_profit_and_loss");
  return (
    <>
      <PageHeader
        title={label}
        description={msg("report.pl.intro")}
        actions={
          <PeriodPicker
            value={range}
            // This one needs both days: an emptied one keeps the day it had.
            onChange={(v) => setRange({ from: v.from || range.from, to: v.to || range.to })}
          />
        }
      />
      <QueryState query={report}>
        {(pl) => (
          <StatementTable
            label={label}
            period={days(range)}
            first={msg("ledger.col.account")}
            columns={[msg("doc.amount")]}
            parts={[
              {
                title: msg("report.income"),
                rows: lines(pl.income),
                empty: msg("report.none"),
                total: { label: msg("report.totalIncome"), amounts: [pl.totalIncome] },
              },
              {
                title: msg("report.expenses"),
                rows: lines(pl.expenses),
                empty: msg("report.none"),
                total: { label: msg("report.totalExpenses"), amounts: [pl.totalExpenses] },
              },
              {
                strong: true,
                total: {
                  label: msg(pl.netProfit < 0 ? "report.netLoss" : "report.netProfit"),
                  amounts: [pl.netProfit],
                },
              },
            ]}
          />
        )}
      </QueryState>
    </>
  );
}

export function BalanceSheet() {
  const [asOf, setAsOf] = useState(() => today());
  const report = useQuery({
    queryKey: ["ledger", "reports", "balance-sheet", asOf],
    queryFn: () => reportsApi.balanceSheet(asOf),
    placeholderData: keepPreviousData,
  });
  const label = msg("menu.fin.reports_balance_sheet");
  return (
    <>
      <PageHeader
        title={label}
        description={msg("report.bs.intro")}
        actions={
          <Field label={msg("bank.asOf")}>
            <Input type="date" value={asOf} onChange={(e) => setAsOf(e.target.value || today())} />
          </Field>
        }
      />
      <QueryState query={report}>
        {(bs) => (
          <div className="space-y-4">
            {bs.difference !== 0 && (
              <Alert tone="danger">
                {msg("report.bs.difference", { amount: formatMoney(bs.difference) })}
              </Alert>
            )}
            <StatementTable
              label={label}
              period={formatDate(asOf)}
              first={msg("ledger.col.account")}
              columns={[msg("doc.amount")]}
              parts={[
                {
                  title: msg("report.assets"),
                  rows: lines(bs.assets),
                  empty: msg("report.none"),
                  total: { label: msg("report.totalAssets"), amounts: [bs.totalAssets] },
                },
                {
                  title: msg("report.liabilities"),
                  rows: lines(bs.liabilities),
                  empty: msg("report.none"),
                  total: { label: msg("report.totalLiabilities"), amounts: [bs.totalLiabilities] },
                },
                {
                  title: msg("report.equity"),
                  rows: [
                    ...lines(bs.equity),
                    { id: "earnings", name: msg("report.currentEarnings"), amounts: [bs.currentEarnings] },
                  ],
                  total: { label: msg("report.totalEquity"), amounts: [bs.totalEquity] },
                },
                {
                  strong: true,
                  total: {
                    label: msg("report.liabilitiesAndEquity"),
                    // Cents, so that adding does not leave 0.30000000000000004.
                    amounts: [Math.round((bs.totalLiabilities + bs.totalEquity) * 10_000) / 10_000],
                  },
                },
              ]}
            />
          </div>
        )}
      </QueryState>
    </>
  );
}
