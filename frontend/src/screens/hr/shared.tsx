"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { AccountCodeSelect, accountLabel } from "@/components/ledger/account-select";
import {
  type Employee,
  type PayItem,
  type PayItemKind,
  type PayItemRate,
  payrollApi,
} from "@/lib/api/hr/payroll";
import { formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = { employees: "/hr/employees", items: "/hr/pay-items", runs: "/hr/payroll-runs" };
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
  const of = msg(`pay.basis.${item.basis}`);
  const text =
    rate.rate === null
      ? msg("pay.bandsOf", { of, count: rate.bands.length })
      : msg("pay.percentOf", { rate: formatNumber(rate.rate), of });
  return rate.cap === null ? text : `${text}, ${msg("pay.atMost", { amount: formatMoney(rate.cap) })}`;
}

/** Works out from a rate, but has none: payroll would refuse. */
export const lacksRate = (item: PayItem) => item.method !== "Fixed" && item.rates.length === 0;

export function howText(item: PayItem): string {
  if (item.method === "Fixed") return msg("pay.fixedEach");
  const rate = rateOn(item) ?? item.rates[0]; // the first may still have to start
  return rate ? rateText(item, rate) : msg("pay.noRate");
}
