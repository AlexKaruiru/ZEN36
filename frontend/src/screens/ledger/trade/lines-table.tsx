"use client";

import { useAccounts } from "@/components/ledger/pickers";
import { type Column, DataTable } from "@/components/ui";
import type { DocumentLine } from "@/lib/api/ledger/trade";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** The lines of an invoice, bill or note, with the names of their accounts. */
export function LinesTable({ lines }: { lines: DocumentLine[] }) {
  const { data: accounts = [] } = useAccounts();
  const accountNames = new Map(accounts.map((a) => [a.code, a.name]));

  const columns: Column<DocumentLine>[] = [
    { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
    {
      id: "account",
      accessorFn: (l) => `${l.accountCode} ${accountNames.get(l.accountCode) ?? ""}`,
      header: msg("ledger.col.account"),
    },
    { accessorKey: "quantity", header: msg("doc.quantity"), meta: { numeric: true } },
    {
      accessorKey: "unitPrice",
      header: msg("doc.unitPrice"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.unitPrice),
    },
    { accessorKey: "taxCode", header: msg("doc.taxCode") },
    {
      accessorKey: "tax",
      header: msg("doc.tax"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.tax),
    },
    {
      accessorKey: "net",
      header: msg("doc.net"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.net),
    },
  ];
  return (
    <DataTable
      label={msg("ledger.journal.lines")}
      columns={columns}
      rows={lines}
      rowId={(l) => String(l.lineNo)}
      searchable={false}
      pageSize={100}
    />
  );
}
