"use client";

import { type Column, StatusBadge } from "@/components/ui";
import type { BankAccount, BankEntry } from "@/lib/api/ledger/bank";
import type { Account } from "@/lib/api/types";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

type Named = Pick<Account, "code" | "name">;

/** `of`: on one account's page, where amounts leaving it are negative and the account itself need not be named. */
export function entryColumns(banks: BankAccount[], accounts: Named[], of?: string): Column<BankEntry>[] {
  const nameIn = (list: Named[], code: string) => list.find((a) => a.code === code)?.name ?? code;
  /** What stands on the other side: for a transfer the other bank account. */
  const other = (e: BankEntry) => {
    if (!e.toBankAccountCode) return nameIn(accounts, e.counterAccountCode);
    return nameIn(banks, e.toBankAccountCode === of ? e.bankAccountCode : e.toBankAccountCode);
  };
  const signed = (e: BankEntry) => (of ? amountOn(e, of) : e.amount);
  return [
    {
      accessorKey: "number",
      header: msg("ledger.col.number"),
      meta: { primary: true },
      cell: ({ row }) => <span className="whitespace-nowrap">{row.original.number}</span>,
    },
    {
      accessorKey: "entryDate",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.entryDate),
    },
    { id: "kind", accessorFn: (e) => msg(`bank.kind.${e.kind}`), header: msg("ledger.col.type") },
    ...(of
      ? []
      : [
          {
            id: "bank",
            accessorFn: (e: BankEntry) => nameIn(banks, e.bankAccountCode),
            header: msg("bank.account"),
          },
        ]),
    { id: "other", accessorFn: other, header: msg("bank.otherSide") },
    { accessorKey: "description", header: msg("ledger.journal.description") },
    {
      id: "amount",
      accessorFn: signed,
      header: msg("doc.amount"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(signed(row.original)),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <StatusBadge status={row.original.status} />,
    },
  ];
}

/** What an entry does to this account: money in is positive, money out negative. */
export const amountOn = (e: BankEntry, account: string) =>
  e.kind === "Receipt" || (e.kind === "Transfer" && e.toBankAccountCode === account) ? e.amount : -e.amount;
