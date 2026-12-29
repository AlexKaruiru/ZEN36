"use client";

import { useQuery } from "@tanstack/react-query";
import { Combobox } from "@/components/ui";
import { clientApi } from "@/lib/api/client";
import type { AccountType } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

/** Lists the whole app shares: loaded once, reloaded when a screen changes them. */
export const useAccounts = () => useQuery({ queryKey: ["ledger", "accounts"], queryFn: clientApi.accounts });
export const useTaxCodes = (enabled = true) =>
  useQuery({ queryKey: ["ledger", "tax-codes"], queryFn: clientApi.taxCodes, enabled });
export const useCurrencies = () =>
  useQuery({ queryKey: ["ledger", "currencies"], queryFn: clientApi.currencies });

export interface PickerProps {
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
  /** Also those no longer in use: for looking back, not for entering. */
  includeInactive?: boolean;
  "aria-label"?: string;
}

interface AccountSelectProps extends PickerProps {
  type?: AccountType | AccountType[];
  /** What `value` is: journals use the account's id, documents its code. */
  by?: "id" | "code";
}

export function AccountSelect({
  type,
  by = "id",
  placeholder,
  includeInactive,
  ...props
}: AccountSelectProps) {
  const { data = [], isLoading } = useAccounts();
  const options = data
    .filter((a) => (includeInactive || a.isActive) && (!type || [type].flat().includes(a.type)))
    .map((a) => ({ value: a[by], label: `${a.code} ${a.name}` }));
  return (
    <Combobox
      options={options}
      placeholder={isLoading ? msg("common.loading") : (placeholder ?? msg("ledger.journal.pickAccount"))}
      {...props}
    />
  );
}
