"use client";

import { Combobox } from "@/components/ui";
import type { AccountType } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";

export interface AccountOption {
  code: string;
  name: string;
  type: AccountType;
}

/** Chooses an account by its code, from a module's own list: its users may not see the ledger itself. */
export function AccountCodeSelect({
  accounts,
  type,
  value,
  onChange,
}: {
  /** Undefined while loading. */
  accounts: AccountOption[] | undefined;
  type: AccountType[];
  value: string;
  onChange: (code: string) => void;
}) {
  return (
    <Combobox
      options={(accounts ?? [])
        .filter((a) => type.includes(a.type))
        .map((a) => ({ value: a.code, label: `${a.code} ${a.name}` }))}
      placeholder={msg(accounts ? "ledger.journal.pickAccount" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

/** "1500 Equipment"; the code alone while the names load. */
export const accountLabel = (accounts: AccountOption[] | undefined, code: string) =>
  `${code} ${accounts?.find((a) => a.code === code)?.name ?? ""}`.trim();
