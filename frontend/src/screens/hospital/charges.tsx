"use client";

import { Card, CardBody, type Column, DataTable, EmptyState, Facts } from "@/components/ui";
import type { Charge, Visit } from "@/lib/api/hospital/hospital";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const money = (
  key: "unitPrice" | "amount" | "payerShare" | "patientShare",
  label: string,
): Column<Charge> => ({
  accessorKey: key,
  header: label,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

export const chargeColumns: Column<Charge>[] = [
  { accessorKey: "description", header: msg("doc.line"), meta: { primary: true } },
  {
    accessorKey: "chargedOn",
    header: msg("hospital.chargedOn"),
    cell: ({ row }) => formatDate(row.original.chargedOn),
  },
  {
    accessorKey: "quantity",
    header: msg("doc.quantity"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.quantity),
  },
  money("unitPrice", msg("doc.unitPrice")),
  money("amount", msg("doc.amount")),
  money("payerShare", msg("hospital.payerPays")),
  money("patientShare", msg("hospital.patientPays")),
];

/** What the visit costs so far, and who pays which part. */
export function Charges({ visit }: { visit: Visit }) {
  return (
    <div className="space-y-4">
      <Card>
        <CardBody>
          <Facts
            items={[
              { label: msg("ledger.col.total"), value: formatMoney(visit.total) },
              { label: msg("hospital.payerPays"), value: formatMoney(visit.payerTotal) },
              { label: msg("hospital.patientPays"), value: formatMoney(visit.patientTotal) },
            ]}
          />
        </CardBody>
      </Card>
      <DataTable
        label={msg("hospital.charges")}
        columns={chargeColumns}
        // Two orders for the same thing on one day are two lines: the place in the list tells them apart.
        rows={visit.charges.map((c, i) => ({ ...c, id: String(i) }))}
        rowId={(c) => (c as Charge & { id: string }).id}
        searchable={false}
        preview={false}
        empty={<EmptyState title={msg("hospital.charges.empty")} />}
      />
    </div>
  );
}
