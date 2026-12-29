"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { PreviewButton } from "@/components/documents/preview";
import { QueryState } from "@/components/query-state";
import { type Column, DataTable, EmptyState, YearSelect } from "@/components/ui";
import { payrollApi, type TaxCard } from "@/lib/api/hr/payroll";
import type { Doc } from "@/lib/documents/document";
import { formatMoney, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { schedule } from "./payroll-returns";

type Month = TaxCard["months"][number];
const amounts = [
  "basic",
  "otherPay",
  "gross",
  "pension",
  "health",
  "housingLevy",
  "otherBeforeTax",
  "taxable",
  "taxCharged",
  "relief",
  "incomeTax",
] as const;
const columns: Column<Month>[] = [
  {
    id: "period",
    accessorFn: (m) => formatMonth(m.period),
    header: msg("asset.month"),
    meta: { primary: true },
    enableSorting: false,
  },
  ...amounts.map((key) => ({
    accessorKey: key,
    header: msg(`hr.taxCard.${key}`),
    enableSorting: false,
    meta: { numeric: true },
    cell: ({ row }: { row: { original: Month } }) => formatMoney(row.original[key]),
  })),
];

/** The yearly tax card (P9). */
export const taxCardPaper = (card: TaxCard): Doc => ({
  ...schedule(msg("hr.taxCard"), String(card.year), columns, card.months),
  fileName: `P9 ${card.employeeCode} ${card.year}`,
  facts: [
    { label: msg("file.for"), value: String(card.year) },
    { label: msg("hr.employee.one"), value: card.employeeName },
    { label: msg("hr.staffNo"), value: card.employeeCode },
    { label: msg("hr.kraPin"), value: card.kraPin },
  ],
});

export function TaxCardTab({ code }: { code: string }) {
  const [year, setYear] = useState(Number(today().slice(0, 4)));
  const card = useQuery({
    queryKey: ["hr", "tax-card", code, year],
    queryFn: () => payrollApi.taxCard(code, year),
  });
  return (
    <QueryState query={card}>
      {(c) => (
        <DataTable
          label={msg("hr.taxCard")}
          columns={columns}
          rows={c.months}
          rowId={(m) => m.period + m.gross}
          searchable={false}
          toolbar={
            <>
              <YearSelect value={year} onChange={setYear} />
              {c.months.length > 0 && <PreviewButton of={() => taxCardPaper(c)} />}
            </>
          }
          empty={<EmptyState title={msg("hr.taxCard.empty", { year })} />}
        />
      )}
    </QueryState>
  );
}
