"use client";

import { type Column, DataTable, type Fact, StatementTable } from "@/components/ui";
import type { PayItemKind, PayrollRun, Payslip } from "@/lib/api/hr/payroll";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

type Totals = Pick<
  PayrollRun,
  "grossTotal" | "deductionsTotal" | "netTotal" | "employerCostTotal" | "payslips"
>;

/** What a run comes to, before and after it is saved. */
export const totalFacts = (run: Totals): Fact[] => [
  { label: msg("pay.gross"), value: formatMoney(run.grossTotal) },
  { label: msg("pay.deductions"), value: formatMoney(run.deductionsTotal) },
  { label: msg("pay.net"), value: formatMoney(run.netTotal) },
  { label: msg("pay.employerCosts"), value: formatMoney(run.employerCostTotal) },
  { label: msg("menu.hr.employees"), value: String(run.payslips.length) },
];

const amount = (key: "basic" | "gross" | "deductions" | "net", header: string): Column<Payslip> => ({
  accessorKey: key,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original[key]),
});

const columns: Column<Payslip>[] = [
  { accessorKey: "employeeName", header: msg("hr.employee.one"), meta: { primary: true } },
  { accessorKey: "employeeCode", header: msg("hr.staffNo") },
  amount("basic", msg("hr.basic")),
  amount("gross", msg("pay.gross")),
  amount("deductions", msg("pay.deductions")),
  amount("net", msg("pay.net")),
];

export function Payslips({ payslips, onOpen }: { payslips: Payslip[]; onOpen: (slip: Payslip) => void }) {
  return (
    <DataTable
      label={msg("pay.payslips")}
      columns={columns}
      rows={payslips}
      rowId={(p) => p.employeeCode}
      onRowClick={onOpen}
      searchable={payslips.length > 10}
    />
  );
}

/** From the basic salary down to what is paid, line by line. */
export function PayslipStatement({ payslip }: { payslip: Payslip }) {
  const rows = (kind: PayItemKind) =>
    payslip.lines
      .filter((l) => l.kind === kind)
      .map((l) => ({ id: l.payItemCode, name: l.payItemName, amounts: [l.amount] }));
  const employer = rows("EmployerCost");
  return (
    <StatementTable
      label={msg("pay.payslip")}
      first={msg("pay.item")}
      columns={[msg("doc.amount")]}
      parts={[
        {
          rows: [{ id: "basic", name: msg("hr.basic"), amounts: [payslip.basic] }, ...rows("Earning")],
          total: { label: msg("pay.gross"), amounts: [payslip.gross] },
        },
        {
          title: msg("pay.deductions"),
          rows: rows("Deduction"),
          empty: msg("common.none"),
          total: { label: msg("pay.deductionsTotal"), amounts: [payslip.deductions] },
        },
        { total: { label: msg("pay.net"), amounts: [payslip.net] }, strong: true },
        ...(employer.length
          ? [
              {
                title: msg("pay.employerCosts"),
                rows: employer,
                total: { label: msg("pay.employerTotal"), amounts: [payslip.employerCost] },
              },
            ]
          : []),
      ]}
    />
  );
}
