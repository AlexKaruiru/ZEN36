"use client";

import { CreditActions } from "@/components/ledger/credits";
import type { Side } from "@/components/ledger/trade";
import { type Column, DataTable, EmptyState, TextLink } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import type { OpenCredit } from "@/lib/api/ledger/trade";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface CreditsTableProps {
  side: Side;
  credits: OpenCredit[];
  /** Customer or supplier names by code; leave out where every row is of the same one. */
  names?: ReadonlyMap<string, string>;
}

export function CreditsTable({ side, credits, names }: CreditsTableProps) {
  const columns: Column<OpenCredit>[] = [
    {
      accessorKey: "number",
      header: msg("ledger.col.number"),
      meta: { primary: true },
      cell: ({ row: { original: c } }) => (
        <TextLink asChild>
          <ScreenLink href={`${c.kind === "Note" ? side.paths.notes : side.paths.settlements}/${c.id}`}>
            {c.number}
          </ScreenLink>
        </TextLink>
      ),
    },
    ...(names
      ? [
          {
            id: "party",
            accessorFn: (c: OpenCredit) => names.get(c.partyCode) ?? c.partyCode,
            header: msg(`${side.key}.party`),
          },
        ]
      : []),
    {
      id: "kind",
      accessorFn: (c) => msg(c.kind === "Note" ? `${side.key}.note` : `${side.key}.settlement`),
      header: msg("credit.type"),
    },
    {
      accessorKey: "date",
      header: msg("ledger.journal.date"),
      cell: ({ row }) => formatDate(row.original.date),
    },
    { accessorKey: "currencyCode", header: msg("doc.currency") },
    {
      accessorKey: "available",
      header: msg("credit.left"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.available),
    },
    {
      id: "actions",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row }) => (
        <span className="flex justify-end gap-2">
          <CreditActions side={side} credit={row.original} size="sm" />
        </span>
      ),
    },
  ];
  return (
    <DataTable
      label={msg(`${side.key}.credits`)}
      columns={columns}
      rows={credits}
      rowId={(c) => c.id}
      searchable={credits.length > 10}
      empty={<EmptyState title={msg(`${side.key}.credits.empty`)} />}
    />
  );
}
