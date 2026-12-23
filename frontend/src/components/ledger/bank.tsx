"use client";

import { useQuery } from "@tanstack/react-query";
import { Combobox, TextLink } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { type BankAccount, bankApi } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";
import type { PickerProps } from "./pickers";

/** Our bank and cash accounts: loaded once, reloaded when a screen changes them. */
export const useBankAccounts = () =>
  useQuery({ queryKey: ["ledger", "bank", "accounts"], queryFn: bankApi.accounts });

/** "KCB, ends in 1234"; empty for a cash box. */
export const bankDetails = (account: BankAccount) =>
  [account.bankName, account.accountNumberLast4 && msg("bank.endsIn", { digits: account.accountNumberLast4 })]
    .filter(Boolean)
    .join(", ");

/** `value` is the bank account's code. except: one that cannot be chosen, such as the account a transfer comes from. */
export function BankSelect({
  except,
  placeholder,
  includeInactive,
  ...props
}: PickerProps & { except?: string }) {
  const { data = [], isLoading } = useBankAccounts();
  const options = data
    .filter((b) => (includeInactive || b.isActive) && b.code !== except)
    .map((b) => ({ value: b.code, label: b.name, hint: bankDetails(b) || b.code }));
  return (
    <Combobox
      options={options}
      placeholder={isLoading ? msg("common.loading") : (placeholder ?? msg("bank.pick"))}
      {...props}
    />
  );
}

/** The bank account's name, opening its page. */
export function BankLink({ code }: { code: string }) {
  const { data: accounts = [] } = useBankAccounts();
  return (
    <TextLink asChild>
      <ScreenLink href={`/ledger/bank/accounts/${code}`}>
        {accounts.find((b) => b.code === code)?.name ?? code}
      </ScreenLink>
    </TextLink>
  );
}
