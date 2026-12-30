"use client";

import { type QueryKey, type UseQueryResult, useQuery } from "@tanstack/react-query";
import type { ReactNode } from "react";
import { AccountCodeSelect, accountLabel } from "@/components/ledger/account-select";
import { QueryState } from "@/components/query-state";
import { Card, EmptyState } from "@/components/ui";
import {
  type Employee,
  type PayItem,
  type PayItemKind,
  type PayItemRate,
  payrollApi,
} from "@/lib/api/hr/payroll";
import { toProblem } from "@/lib/api/problem";
import { formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  employees: "/hr/employees",
  items: "/hr/pay-items",
  runs: "/hr/payroll-runs",
  returns: "/hr/payroll-returns",
  leave: "/hr/leave",
  leaving: "/hr/leaving",
  suspensions: "/hr/suspensions",
  balances: "/hr/leave-balances",
  attendance: "/hr/attendance",
  screens: "/hr/clock-screen",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["hr"]];

export const useEmployees = () => useQuery({ queryKey: ["hr", "employees"], queryFn: payrollApi.employees });
export const usePayItems = () => useQuery({ queryKey: ["hr", "items"], queryFn: payrollApi.payItems });
export const useRuns = () => useQuery({ queryKey: ["hr", "runs"], queryFn: payrollApi.runs });
const useAccounts = () => useQuery({ queryKey: ["hr", "accounts"], queryFn: payrollApi.accounts });

/** code -> "6010 Allowances". */
export function useAccountLabel() {
  const { data } = useAccounts();
  return (code: string | null) => code && accountLabel(data, code);
}

export function PayAccountSelect(props: Omit<Parameters<typeof AccountCodeSelect>[0], "accounts">) {
  return <AccountCodeSelect accounts={useAccounts().data} {...props} />;
}

export const hasLeft = (e: Pick<Employee, "exitDate">) => e.exitDate !== null && e.exitDate < today();

/** The accounts each kind of pay item goes to (the backend checks the same). */
export const accountsOf = (kind: PayItemKind) => ({
  expense: kind !== "Deduction",
  liability: kind !== "Earning",
});

/** The rate in force on a day: the latest that started by then. */
export const rateOn = (item: Pick<PayItem, "rates">, day = today()): PayItemRate | undefined =>
  item.rates.filter((r) => r.effectiveFrom <= day).at(-1);

/** "6% of gross pay, at most 6,480.00". */
export function rateText(item: Pick<PayItem, "basis">, rate: PayItemRate): string {
  if (rate.amount !== null) return msg("pay.perHead", { amount: formatMoney(rate.amount) });
  const of = msg(`pay.basis.${item.basis}`);
  const text =
    rate.rate === null
      ? msg("pay.bandsOf", { of, count: rate.bands.length })
      : msg("pay.percentOf", { rate: formatNumber(rate.rate), of });
  return [
    text,
    rate.minimum !== null && msg("pay.atLeast", { amount: formatMoney(rate.minimum) }),
    rate.cap !== null && msg("pay.atMost", { amount: formatMoney(rate.cap) }),
  ]
    .filter(Boolean)
    .join(", ");
}

/** Works out from a rate, but has none: payroll would refuse. */
export const lacksRate = (item: PayItem) => item.method !== "Fixed" && item.rates.length === 0;

export function howText(item: PayItem): string {
  if (item.method === "Fixed") return msg("pay.fixedEach");
  const rate = rateOn(item) ?? item.rates[0]; // the first may still have to start
  return rate ? rateText(item, rate) : msg("pay.noRate");
}

/** For one's own leave and attendance: says what to do while HR has not linked the user to an employee. */
export function LinkedQuery<T>({
  query,
  children,
}: {
  query: UseQueryResult<T>;
  children: (data: T) => ReactNode;
}) {
  if (query.error && toProblem(query.error).code === "hr.not_linked") {
    return (
      <Card>
        <EmptyState title={msg("hr.notLinked")} description={msg("hr.notLinked.body")} />
      </Card>
    );
  }
  return <QueryState query={query}>{children}</QueryState>;
}
