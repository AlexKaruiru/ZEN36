"use client";

import { type Column, DataTable, EmptyState } from "@/components/ui";
import type { AgingRow } from "@/lib/api/ledger/trade";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const buckets = ["current", "days1To30", "days31To60", "days61To90", "over90", "total"] as const;

/** One total per currency: amounts in different currencies are never added up. */
export function agingTotals(rows: AgingRow[]): AgingRow[] {
  const totals = new Map<string, AgingRow>();
  for (const row of rows) {
    const sum = totals.get(row.currencyCode) ?? {
      ...row,
      code: "",
      name: "",
      current: 0,
      days1To30: 0,
      days31To60: 0,
      days61To90: 0,
      over90: 0,
      total: 0,
    };
    for (const b of buckets) sum[b] = Math.round((sum[b] + row[b]) * 100) / 100;
    totals.set(row.currencyCode, sum);
  }
  return [...totals.values()];
}

const amounts: Column<AgingRow>[] = buckets.map((b) => ({
  accessorKey: b,
  header: msg(`aging.${b}`),
  meta: { numeric: true },
  cell: ({ row }) =>
    row.original[b] === 0 ? (
      <span className="text-muted">–</span>
    ) : (
      <span className={b === "total" ? "font-semibold" : b === "over90" ? "text-danger" : undefined}>
        {formatMoney(row.original[b])}
      </span>
    ),
}));

export function AgingTable({
  label,
  party,
  rows,
  onOpen,
}: {
  label: string;
  /** Heading of the first column: "Customer". */
  party: string;
  rows: AgingRow[];
  onOpen: (code: string) => void;
}) {
  const currency: Column<AgingRow> = { accessorKey: "currencyCode", header: msg("doc.currency") };
  return (
    <div className="space-y-6">
      {rows.length > 0 && (
        <DataTable
          label={msg("aging.totals")}
          columns={[{ ...currency, meta: { primary: true } }, ...amounts]}
          rows={agingTotals(rows)}
          rowId={(r) => r.currencyCode}
          searchable={false}
        />
      )}
      <DataTable
        label={label}
        columns={[{ accessorKey: "name", header: party, meta: { primary: true } }, currency, ...amounts]}
        rows={rows}
        rowId={(r) => `${r.code}-${r.currencyCode}`}
        onRowClick={(r) => onOpen(r.code)}
        empty={<EmptyState title={msg("aging.empty")} />}
      />
    </div>
  );
}
