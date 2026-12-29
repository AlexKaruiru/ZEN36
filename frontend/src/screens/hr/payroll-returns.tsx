"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { PreviewButton } from "@/components/documents/preview";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Field,
  MonthInput,
  PageHeader,
  StatementTable,
  Tabs,
} from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import {
  type PayrollReturnLine,
  type PayrollReturns,
  type PayrollTax,
  payrollApi,
} from "@/lib/api/hr/payroll";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { addDays, formatDate, formatMoney, formatMonth, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths } from "./shared";

type Line = PayrollReturnLine;

/** A list with its amounts added up, as the authorities ask for it. */
export function schedule<T>(title: string, period: string, columns: Column<T>[], rows: T[]): Doc {
  const table = tableOf(columns, rows);
  const sums = table.columns.map(({ kind }, i) =>
    kind === "money"
      ? table.rows.reduce((sum, r) => sum + Math.round(Number(r.cells[i] ?? 0) * 100), 0) / 100
      : i === 0
        ? msg("ledger.col.total")
        : null,
  );
  return {
    title,
    fileName: `${title} ${period}`,
    facts: [{ label: msg("file.for"), value: period }],
    tables: [{ ...table, total: sums }],
  };
}

const name: Column<Line> = {
  accessorKey: "employeeName",
  header: msg("ledger.col.name"),
  meta: { primary: true },
};
const staffNo: Column<Line> = { accessorKey: "employeeCode", header: msg("hr.staffNo") };
const number = (key: "kraPin" | "idNumber" | "nssfNumber" | "shaNumber"): Column<Line> => ({
  id: key,
  accessorFn: (l) => l.numbers[key] ?? "",
  header: msg(`hr.${key}`),
});
const amount = (id: string, header: string, of: (line: Line) => number): Column<Line> => ({
  id,
  accessorFn: of,
  header,
  enableGlobalFilter: false,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(of(row.original)),
});
const gross = amount("gross", msg("pay.gross"), (l) => l.gross);
const both = (employee: (l: Line) => number, employer: (l: Line) => number) => [
  amount("employee", msg("pay.share.employee"), employee),
  amount("employer", msg("pay.share.employer"), employer),
  amount("total", msg("ledger.col.total"), (l) => Math.round((employee(l) + employer(l)) * 100) / 100),
];

/** Who is on the return of each tax, and with what. The training levy is one amount a head and needs no list. */
const lists: [PayrollTax, Column<Line>[]][] = [
  [
    "IncomeTax",
    [
      name,
      number("kraPin"),
      amount("basic", msg("hr.basic"), (l) => l.basic),
      gross,
      amount("pension", msg("pay.forTax.Pension"), (l) => l.pensionEmployee),
      amount("health", msg("pay.forTax.Health"), (l) => l.health),
      amount("levy", msg("pay.forTax.HousingLevy"), (l) => l.housingLevyEmployee),
      amount("taxable", msg("pay.taxablePay"), (l) => l.taxable),
      amount("charged", msg("hr.taxCard.taxCharged"), (l) => l.taxCharged),
      amount("relief", msg("pay.relief"), (l) => l.relief),
      amount("tax", msg("hr.taxCard.incomeTax"), (l) => l.incomeTax),
    ],
  ],
  [
    "Pension",
    [
      name,
      staffNo,
      number("idNumber"),
      number("kraPin"),
      number("nssfNumber"),
      gross,
      ...both(
        (l) => l.pensionEmployee,
        (l) => l.pensionEmployer,
      ),
    ],
  ],
  [
    "Health",
    [
      name,
      staffNo,
      number("idNumber"),
      number("kraPin"),
      number("shaNumber"),
      gross,
      amount("health", msg("pay.forTax.Health"), (l) => l.health),
    ],
  ],
  [
    "HousingLevy",
    [
      name,
      number("idNumber"),
      number("kraPin"),
      gross,
      ...both(
        (l) => l.housingLevyEmployee,
        (l) => l.housingLevyEmployer,
      ),
    ],
  ],
];

/** The month before this one: the one whose returns are due. */
const lastMonth = () => `${addDays(`${today().slice(0, 7)}-01`, -1).slice(0, 7)}-01`;

export default function PayrollReturnsScreen() {
  const [month, setMonth] = useState(lastMonth);
  const returns = useQuery({
    queryKey: ["hr", "returns", month],
    queryFn: () => payrollApi.returns(month),
    enabled: month !== "",
  });
  return (
    <>
      <PageHeader title={msg("menu.hr.payroll_returns")} description={msg("pay.returns.intro")} />
      <div className="space-y-6">
        <Card>
          <CardBody className="max-w-md">
            <Field label={msg("asset.month")} required>
              <MonthInput value={month} onChange={setMonth} />
            </Field>
          </CardBody>
        </Card>
        {month && <QueryState query={returns}>{(r) => <Returns returns={r} />}</QueryState>}
      </div>
    </>
  );
}

/** One line for each thing that is missing, with everyone it is missing for. */
export function problemTexts(problems: PayrollReturns["problems"]): string[] {
  const kinds = [...new Set(problems.map((p) => p.problem))];
  return kinds.map((kind) =>
    msg(`pay.returns.problem.${kind}`, {
      what: problems
        .filter((p) => p.problem === kind)
        .map((p) => (kind === "TaxNotSetUp" ? msg(`pay.forTax.${p.what as PayrollTax}`) : p.what))
        .join(", "),
    }),
  );
}

function Returns({ returns }: { returns: PayrollReturns }) {
  const { open } = useWorkspace();
  const month = formatMonth(returns.period);
  const problems = problemTexts(returns.problems);
  return (
    <>
      {problems.length > 0 && (
        <Alert tone="warning" title={msg("filing.check")}>
          {problems.map((text) => (
            <p key={text}>{text}</p>
          ))}
        </Alert>
      )}
      {returns.lines.length === 0 ? (
        <EmptyState title={msg("pay.returns.empty", { month })} description={msg("pay.returns.emptyBody")} />
      ) : (
        <>
          <div className="space-y-2">
            <p className="text-muted text-sm">
              {msg("pay.returns.due", { day: formatDate(returns.dueOn), runs: returns.runs.join(", ") })}
            </p>
            <StatementTable
              label={`${msg("menu.hr.payroll_returns")}, ${month}`}
              first={msg("pay.returns.payTo")}
              columns={[msg("pay.share.employee"), msg("pay.share.employer"), msg("ledger.col.total")]}
              period={month}
              parts={[
                {
                  rows: returns.totals.map((t) => ({
                    id: t.tax,
                    name: msg(`pay.returns.to.${t.tax}`),
                    amounts: [t.employee, t.employer, t.total],
                  })),
                },
              ]}
            />
          </div>
          <Tabs
            tabs={lists.map(([tax, columns]) => {
              const label = msg(`pay.forTax.${tax}`);
              return {
                id: tax,
                label,
                content: (
                  <DataTable
                    label={label}
                    columns={columns}
                    rows={returns.lines}
                    rowId={(l) => `${l.employeeCode} ${returns.lines.indexOf(l)}`}
                    onRowClick={(l) => open(`${paths.employees}/${l.employeeCode}`)}
                    searchable={returns.lines.length > 10}
                    preview={false}
                    toolbar={<PreviewButton of={() => schedule(label, month, columns, returns.lines)} />}
                  />
                ),
              };
            })}
          />
        </>
      )}
    </>
  );
}
