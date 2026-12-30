"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { posting } from "@/components/journal-records";
import { PostingBadge } from "@/components/posting";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Tabs,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Employee, type EmployeePayslip, type PayItem, payrollApi } from "@/lib/api/hr/payroll";
import { formatDate, formatMoney, formatMonth } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ContractsTab } from "./contract-parts";
import { EmployeeDialog } from "./employee-dialog";
import { EmployeeItemsDialog } from "./employee-items-dialog";
import { EmployeeBadge } from "./employees";
import { NoticeDialog } from "./leaving-parts";
import { RehireDialog } from "./rehire-dialog";
import { hasLeft, howText, paths, useEmployees, usePayItems } from "./shared";
import { TaxCardTab } from "./tax-card";
import { TaxNumbersDialog, taxNumberFields } from "./tax-numbers";

export default function EmployeeScreen() {
  const code = useScreenTab().params.code ?? "";
  const employee = useQuery({
    queryKey: ["hr", "employee", code],
    queryFn: () => payrollApi.employee(code),
  });
  return <QueryState query={employee}>{(e) => <EmployeePage employee={e} />}</QueryState>;
}

function EmployeePage({ employee }: { employee: Employee }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(employee.name), [setTitle, employee.name]);
  const canEdit = useCan("hr.employees.edit");
  const seesPay = useCan("hr.payroll.view");
  const leaves = useCan("hr.leaving.manage");
  const [editing, setEditing] = useState(false);
  const [leaving, setLeaving] = useState(false);
  const [numbers, setNumbers] = useState(false);
  const [rehiring, setRehiring] = useState(false);
  const { data: staff } = useEmployees();
  const again = staff?.find((e) => e.previousCode === employee.code);
  return (
    <>
      <PageHeader
        title={
          <span className="flex items-center gap-3">
            {employee.name}
            <EmployeeBadge employee={employee} />
          </span>
        }
        description={employee.code}
        actions={
          <>
            {leaves && !employee.hasGivenNotice && !hasLeft(employee) && (
              <Button variant="secondary" onClick={() => setLeaving(true)}>
                {msg("hr.leaving.enter")}
              </Button>
            )}
            {canEdit && staff && !again && hasLeft(employee) && (
              <Button onClick={() => setRehiring(true)}>{msg("hr.rehire")}</Button>
            )}
            {canEdit && (
              <Button variant="secondary" onClick={() => setNumbers(true)}>
                {msg("hr.taxNumbers")}
              </Button>
            )}
            {canEdit && (
              <Button variant="secondary" onClick={() => setEditing(true)}>
                {msg("common.edit")}
              </Button>
            )}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("hr.basic"), value: formatMoney(employee.basicSalary) },
                { label: msg("hr.department"), value: employee.department },
                { label: msg("hr.jobTitle"), value: employee.jobTitle },
                { label: msg("hr.hired"), value: formatDate(employee.hireDate) },
                { label: msg("hr.lastDay"), value: employee.exitDate && formatDate(employee.exitDate) },
                {
                  label: msg("hr.rehire.before"),
                  value: employee.previousCode && <PersonLink code={employee.previousCode} />,
                },
                { label: msg("hr.rehire.after"), value: again && <PersonLink code={again.code} /> },
                ...taxNumberFields.map((key) => ({
                  label: msg(`hr.${key}`),
                  value: employee.taxNumbers[key],
                })),
              ]}
            />
          </CardBody>
        </Card>
        <Tabs
          tabs={[
            {
              id: "contracts",
              label: msg("menu.hr.contracts"),
              content: <ContractsTab employee={employee} />,
            },
            ...(seesPay
              ? [
                  { id: "items", label: msg("menu.hr.pay_items"), content: <Items employee={employee} /> },
                  { id: "payslips", label: msg("pay.payslips"), content: <Payslips code={employee.code} /> },
                  { id: "taxCard", label: msg("hr.taxCard"), content: <TaxCardTab code={employee.code} /> },
                ]
              : []),
          ]}
        />
      </div>
      {rehiring && <RehireDialog employee={employee} onClose={() => setRehiring(false)} />}
      {leaving && <NoticeDialog employeeCode={employee.code} onClose={() => setLeaving(false)} />}
      {numbers && <TaxNumbersDialog employee={employee} onClose={() => setNumbers(false)} />}
      {editing && <EmployeeDialog employee={employee} onClose={() => setEditing(false)} />}
    </>
  );
}

/** The same person's other staff number. */
function PersonLink({ code }: { code: string }) {
  return (
    <ScreenLink className="text-primary underline" href={`${paths.employees}/${encodeURIComponent(code)}`}>
      {code}
    </ScreenLink>
  );
}

interface ItemRow {
  item: PayItem;
  /** Only when it is set per employee. */
  amount: number | null;
}

const itemColumns: Column<ItemRow>[] = [
  { id: "name", accessorFn: (r) => r.item.name, header: msg("pay.item"), meta: { primary: true } },
  { id: "kind", accessorFn: (r) => msg(`pay.kind.${r.item.kind}`), header: msg("pay.kind") },
  {
    id: "how",
    accessorFn: (r) => (r.amount === null ? howText(r.item) : formatMoney(r.amount)),
    header: msg("pay.how"),
  },
  {
    id: "why",
    accessorFn: (r) => msg(r.item.appliesToAll ? "pay.everyone" : "pay.thisEmployee"),
    header: msg("pay.who"),
  },
];

/** What the next payroll adds to and takes from the basic salary: the employee's own items and those for everyone. */
function Items({ employee }: { employee: Employee }) {
  const canEdit = useCan("hr.pay_items.edit");
  const items = usePayItems();
  const [changing, setChanging] = useState(false);
  const own = new Map(employee.payItems.map((p) => [p.payItemCode, p.amount]));
  return (
    <QueryState query={items}>
      {(all) => (
        <>
          <DataTable
            label={msg("menu.hr.pay_items")}
            columns={itemColumns}
            rows={all
              .filter((item) => item.isActive && (item.appliesToAll || own.has(item.code)))
              .map((item) => ({ item, amount: own.get(item.code) ?? null }))}
            rowId={(r) => r.item.code}
            searchable={false}
            toolbar={
              canEdit && (
                <Button variant="secondary" onClick={() => setChanging(true)}>
                  {msg("hr.items.change")}
                </Button>
              )
            }
            empty={<EmptyState title={msg("hr.items.empty")} />}
          />
          {changing && (
            <EmployeeItemsDialog employee={employee} items={all} onClose={() => setChanging(false)} />
          )}
        </>
      )}
    </QueryState>
  );
}

const money = (key: "gross" | "deductions" | "net", header: string): Column<EmployeePayslip> => ({
  id: key,
  accessorFn: (p) => p.payslip[key],
  header,
  meta: { numeric: true },
  cell: ({ row }) => formatMoney(row.original.payslip[key]),
});

const slipColumns: Column<EmployeePayslip>[] = [
  {
    accessorKey: "period",
    header: msg("asset.month"),
    meta: { primary: true },
    cell: ({ row }) => formatMonth(row.original.period),
  },
  money("gross", msg("pay.gross")),
  money("deductions", msg("pay.deductions")),
  money("net", msg("pay.net")),
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => (
      <PostingBadge
        record={{ ...posting(row.original), number: row.original.runNumber, postingError: null }}
      />
    ),
  },
];

function Payslips({ code }: { code: string }) {
  const { open } = useWorkspace();
  const payslips = useQuery({
    queryKey: ["hr", "payslips", code],
    queryFn: () => payrollApi.payslipsOf(code),
  });
  return (
    <QueryState query={payslips}>
      {(rows) => (
        <DataTable
          label={msg("pay.payslips")}
          columns={slipColumns}
          rows={rows}
          rowId={(p) => p.runId}
          onRowClick={(p) => open(`${paths.runs}/${p.runId}/payslips/${code}`)}
          searchable={false}
          empty={<EmptyState title={msg("pay.payslips.empty")} />}
        />
      )}
    </QueryState>
  );
}
