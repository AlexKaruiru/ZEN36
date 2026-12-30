"use client";

import {
  type Column,
  DataTable,
  type Fact,
  type StatementPart,
  StatementTable,
  statementDocTable,
} from "@/components/ui";
import type { PayItemKind, PayrollRun, Payslip } from "@/lib/api/hr/payroll";
import { approvalLines, markOf } from "@/lib/documents/approval";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { formatMoney, formatMonth, formatNumber } from "@/lib/format";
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

/** Why the basic salary is less than usual; nothing when the whole month is paid. */
export function payDaysText(slip: Payslip): string | null {
  if (slip.fullBasic === null) return null;
  const away = [
    ["pay.days.notEmployed", slip.notEmployedDays],
    ["pay.days.unpaidLeave", slip.unpaidLeaveDays],
    ["pay.days.absent", slip.absentDays],
    ["pay.days.suspended", slip.suspendedDays],
  ] as const;
  const less = away.filter(([, days]) => days > 0);
  return msg("pay.days", {
    basic: formatMoney(slip.fullBasic),
    paid: formatNumber(
      Math.max(
        0,
        less.reduce((left, [, days]) => left - days, slip.workingDays),
      ),
    ),
    working: formatNumber(slip.workingDays),
    less: less.map(([key, days]) => msg(key, { days: formatNumber(days) })).join(", "),
  });
}

/** From the basic salary down to what is paid, line by line. */
function payslipParts(payslip: Payslip): StatementPart[] {
  const rows = (kind: PayItemKind) =>
    payslip.lines
      .filter((l) => l.kind === kind)
      .map((l) => ({ id: l.payItemCode, name: l.payItemName, amounts: [l.amount] }));
  const employer = rows("EmployerCost");
  return [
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
  ];
}

export function PayslipStatement({ payslip }: { payslip: Payslip }) {
  return (
    <StatementTable
      label={msg("pay.payslip")}
      first={msg("pay.item")}
      columns={[msg("doc.amount")]}
      parts={payslipParts(payslip)}
    />
  );
}

/** Not approved yet, or refused: it says so across the page. */
export const payslipPaper = (run: PayrollRun, slip: Payslip): Doc => ({
  title: msg("pay.payslip"),
  number: formatMonth(run.period),
  fileName: `${msg("pay.payslip")} ${slip.employeeCode} ${run.period.slice(0, 7)}`,
  mark: markOf(run),
  facts: [
    { label: msg("hr.employee.one"), value: slip.employeeName },
    { label: msg("hr.staffNo"), value: slip.employeeCode },
    { label: msg("pay.payDate"), value: run.payDate },
    { label: msg("pay.taxablePay"), value: formatMoney(slip.taxable) },
    { label: msg("pay.daysPaid"), value: payDaysText(slip) },
  ],
  tables: [statementDocTable(msg("pay.item"), [msg("doc.amount")], payslipParts(slip))],
});

/** Everyone's pay of the month on one list, to check and sign. */
export const payrollPaper = (run: PayrollRun): Doc => ({
  title: msg("file.payroll"),
  number: run.number,
  mark: markOf(run),
  facts: [
    { label: msg("file.for"), value: formatMonth(run.period) },
    { label: msg("pay.payDate"), value: run.payDate },
    { label: msg("menu.hr.employees"), value: run.payslips.length },
    ...approvalLines({ createdBy: run.changedBy, verifiedBy: run.verifiedBy }),
  ],
  tables: [
    {
      ...tableOf(columns, run.payslips),
      total: [
        msg("ledger.col.total"),
        null,
        run.payslips.reduce((sum, p) => sum + Math.round(p.basic * 10_000), 0) / 10_000,
        run.grossTotal,
        run.deductionsTotal,
        run.netTotal,
      ],
    },
  ],
  sums: [{ label: msg("pay.employerCosts"), value: run.employerCostTotal }],
  sign: [msg("file.paidBy"), msg("file.approvedBy")],
});
