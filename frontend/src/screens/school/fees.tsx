"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  Alert,
  AmountInput,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Tabs,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import {
  type BilledStudent,
  type BillingRun,
  type Bursary,
  type FeeStructure,
  type Grade,
  schoolApi,
  type Term,
} from "@/lib/api/school/school";
import { formatDate, formatMoney, formatNumber, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { FeeDialog } from "./fee-dialog";
import {
  GradeSelect,
  paths,
  refresh,
  StudentSelect,
  streamName,
  TermSelect,
  useGrades,
  useSchoolChoices,
  WithTerm,
} from "./shared";

export default function FeesScreen() {
  const { data: choices } = useSchoolChoices();
  const canBill = useCan("edu.fees.bill");
  const [billing, setBilling] = useState(false);
  const [run, setRun] = useState<BillingRun | null>(null);
  return (
    <WithTerm>
      {(term, select, terms) => (
        <>
          <PageHeader
            title={msg("menu.edu.fees")}
            description={msg("school.fees.intro")}
            actions={
              <>
                {select}
                {canBill && (
                  <Button disabled={!choices?.feesReady} onClick={() => setBilling(true)}>
                    {msg("school.bill")}
                  </Button>
                )}
              </>
            }
          />
          {choices?.feesReady === false && (
            <Alert tone="warning" title={msg("school.fees.notReady")} className="mb-6">
              {msg("school.fees.notReadyBody")}
            </Alert>
          )}
          {run && <RunAlert run={run} />}
          <Tabs
            tabs={[
              {
                id: "structures",
                label: msg("school.fees.structures"),
                content: <Structures key={term.code} term={term} terms={terms} />,
              },
              { id: "billed", label: msg("school.billed"), content: <Billed term={term} /> },
              { id: "bursaries", label: msg("school.bursaries"), content: <Bursaries term={term} /> },
            ]}
          />
          {billing && <BillDialog term={term} onClose={() => setBilling(false)} onDone={setRun} />}
        </>
      )}
    </WithTerm>
  );
}

const useFees = (term: string) =>
  useQuery({ queryKey: ["school", "fees", term], queryFn: () => schoolApi.fees(term) });

function RunAlert({ run }: { run: BillingRun }) {
  return (
    <Alert
      tone={run.failed.length ? "warning" : "success"}
      title={msg("school.bill.done", { count: run.billed, amount: formatMoney(run.amount) })}
      className="mb-6"
    >
      {run.alreadyBilled > 0 && <p>{msg("school.bill.already", { count: run.alreadyBilled })}</p>}
      {run.failed.map((f) => (
        <p key={f.admissionNo}>
          {f.admissionNo}: {f.message}
        </p>
      ))}
    </Alert>
  );
}

function BillDialog({
  term,
  onClose,
  onDone,
}: {
  term: Term;
  onClose: () => void;
  onDone: (run: BillingRun) => void;
}) {
  const { data: grades } = useGrades();
  const { data: fees } = useFees(term.code);
  const [grade, setGrade] = useState("");
  const withFees = grades?.filter((g) => fees?.some((f) => f.gradeCode === g.code));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.bill.title", { term: term.name })}
      description={msg("school.bill.body")}
      submitLabel={msg("school.bill")}
      disabled={!withFees?.length}
      action={() => schoolApi.bill(term.code, grade || null)}
      refresh={[...refresh, ["ar"]]}
      onDone={onDone}
    >
      {withFees?.length === 0 ? (
        <Alert tone="warning">{msg("school.fees.empty")}</Alert>
      ) : (
        <Field label={msg("school.grade")}>
          <GradeSelect grades={withFees} value={grade} onChange={setGrade} none={msg("school.allGrades")} />
        </Field>
      )}
    </ActionDialog>
  );
}

const structureColumns = (grades: Grade[]): Column<FeeStructure>[] => [
  {
    id: "grade",
    accessorFn: (f) => grades.find((g) => g.code === f.gradeCode)?.name ?? f.gradeCode,
    header: msg("school.grade"),
    meta: { primary: true },
  },
  {
    id: "lines",
    accessorFn: (f) => f.lines.map((l) => l.description).join(", "),
    header: msg("school.fees.lines"),
  },
  {
    id: "everyone",
    accessorFn: (f) =>
      f.lines.filter((l) => !l.optional && !l.boardersOnly).reduce((sum, l) => sum + l.amount, 0),
    header: msg("school.fees.everyone"),
    meta: { numeric: true },
    cell: ({ getValue }) => formatMoney(getValue() as number),
  },
  {
    accessorKey: "total",
    header: msg("school.fees.withAll"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.total),
  },
  {
    id: "billed",
    accessorFn: (f) => msg(f.billed ? "school.billed" : "school.fees.open"),
    header: msg("ledger.col.status"),
    cell: ({ row }) => (
      <Badge tone={row.original.billed ? "success" : "neutral"}>
        {msg(row.original.billed ? "school.billed" : "school.fees.open")}
      </Badge>
    ),
  },
];

function Structures({ term, terms }: { term: Term; terms: Term[] }) {
  const canManage = useCan("edu.fees.manage");
  const fees = useFees(term.code);
  const { data: grades = [] } = useGrades();
  const [editing, setEditing] = useState<FeeStructure | "new" | null>(null);
  const [copying, setCopying] = useState(false);
  return (
    <QueryState query={fees}>
      {(all) => (
        <>
          <DataTable
            label={msg("school.fees.structures")}
            columns={structureColumns(grades)}
            rows={all}
            rowId={(f) => f.gradeCode}
            onRowClick={setEditing}
            searchable={false}
            toolbar={
              canManage && (
                <>
                  {terms.length > 1 && (
                    <Button variant="secondary" onClick={() => setCopying(true)}>
                      {msg("school.fees.copy")}
                    </Button>
                  )}
                  <Button onClick={() => setEditing("new")}>{msg("school.fees.set")}</Button>
                </>
              )
            }
            empty={<EmptyState title={msg("school.fees.empty")} description={msg("school.fees.emptyBody")} />}
          />
          {editing && (
            <FeeDialog
              term={term}
              grades={grades}
              fees={editing === "new" ? undefined : editing}
              readOnly={!canManage}
              onClose={() => setEditing(null)}
            />
          )}
          {copying && (
            <CopyDialog
              term={term}
              terms={terms.filter((t) => t.code !== term.code)}
              onClose={() => setCopying(false)}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

function CopyDialog({ term, terms, onClose }: { term: Term; terms: Term[]; onClose: () => void }) {
  const [from, setFrom] = useState(
    terms.filter((t) => t.startDate < term.startDate).at(-1)?.code ?? terms.at(-1)?.code ?? "",
  );
  const [percent, setPercent] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.fees.copyTitle", { term: term.name })}
      description={msg("school.fees.copyBody")}
      submitLabel={msg("school.fees.copy")}
      action={() =>
        schoolApi.copyFees({
          fromTermCode: from,
          toTermCode: term.code,
          increasePercent: percent ? Number(percent) : null,
        })
      }
      refresh={refresh}
    >
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.fees.copyFrom")} required>
          <TermSelect terms={terms} value={from} onChange={setFrom} />
        </Field>
        <Field label={msg("school.fees.increase")} hint={msg("school.fees.increaseHint")}>
          <Input type="number" step="any" value={percent} onChange={(e) => setPercent(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}

function Billed({ term }: { term: Term }) {
  const { open } = useWorkspace();
  const { data: grades } = useGrades();
  const billed = useQuery({
    queryKey: ["school", "billed", term.code],
    queryFn: () => schoolApi.billed(term.code),
  });
  const columns: Column<BilledStudent>[] = [
    { accessorKey: "name", header: msg("school.student"), meta: { primary: true } },
    { accessorKey: "admissionNo", header: msg("school.admissionNo") },
    {
      id: "stream",
      accessorFn: (b) => (b.streamCode ? streamName(grades, b.streamCode) : ""),
      header: msg("school.stream"),
    },
    {
      id: "invoice",
      accessorFn: (b) => b.invoiceNumber || msg("school.fees.bursaryAll"),
      header: msg("school.invoice"),
    },
    {
      id: "day",
      accessorFn: (b) => b.billedAt,
      header: msg("school.billedOn"),
      cell: ({ row }) => formatDate(today(new Date(row.original.billedAt))),
    },
    {
      accessorKey: "discount",
      header: msg("school.bursary"),
      meta: { numeric: true },
      cell: ({ row }) => (row.original.discount ? formatMoney(row.original.discount) : ""),
    },
    {
      accessorKey: "amount",
      header: msg("file.charged"),
      meta: { numeric: true },
      cell: ({ row }) => formatMoney(row.original.amount),
    },
  ];
  return (
    <QueryState query={billed}>
      {(all) => (
        <DataTable
          label={msg("school.billed")}
          columns={columns}
          rows={all}
          rowId={(b) => `${b.admissionNo} ${b.invoiceNumber} ${b.billedAt}`}
          onRowClick={(b) => open(`${paths.students}/${encodeURIComponent(b.admissionNo)}`)}
          empty={<EmptyState title={msg("school.billed.empty")} />}
        />
      )}
    </QueryState>
  );
}

const bursaryColumns: Column<Bursary>[] = [
  { accessorKey: "studentName", header: msg("school.student"), meta: { primary: true } },
  { accessorKey: "admissionNo", header: msg("school.admissionNo") },
  { accessorKey: "name", header: msg("school.bursary") },
  {
    id: "worth",
    accessorFn: (b) => (b.percent ? `${formatNumber(b.percent)} %` : formatMoney(b.amount ?? 0)),
    header: msg("school.bursary.worth"),
    meta: { numeric: true },
  },
];

function Bursaries({ term }: { term: Term }): ReactNode {
  const canManage = useCan("edu.fees.manage");
  const bursaries = useQuery({
    queryKey: ["school", "bursaries", term.code],
    queryFn: () => schoolApi.bursaries(term.code),
  });
  return (
    <QueryState query={bursaries}>
      {(all) => (
        <SetupList
          label={msg("school.bursaries")}
          columns={bursaryColumns}
          rows={all}
          rowId={(b) => `${b.admissionNo} ${b.name}`}
          name={(b) => `${b.name}, ${b.studentName}`}
          empty={msg("school.bursaries.empty")}
          readOnly={!canManage}
          add={(onClose) => <BursaryDialog term={term} onClose={onClose} />}
          remove={{ effect: msg("school.bursary.remove"), action: schoolApi.removeBursary, refresh }}
        />
      )}
    </QueryState>
  );
}

function BursaryDialog({ term, onClose }: { term: Term; onClose: () => void }) {
  const [student, setStudent] = useState("");
  const [name, setName] = useState("");
  const [kind, setKind] = useState<"percent" | "amount">("percent");
  const [value, setValue] = useState("");
  const worth = parseAmount(value);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.bursary.new")}
      description={msg("school.bursary.body", { term: term.name })}
      submitLabel={msg("common.save")}
      action={() =>
        schoolApi.addBursary({
          termCode: term.code,
          admissionNo: student,
          name,
          percent: kind === "percent" ? worth : null,
          amount: kind === "amount" ? worth : null,
        })
      }
      refresh={refresh}
    >
      <Field label={msg("school.student")} required>
        <StudentSelect year={term.year} value={student} onChange={setStudent} />
      </Field>
      <Field label={msg("ledger.col.name")} required hint={msg("school.bursary.nameHint")}>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.bursary.kind")}>
          <Select value={kind} onChange={(e) => setKind(e.target.value as typeof kind)}>
            <option value="percent">{msg("school.bursary.percent")}</option>
            <option value="amount">{msg("school.bursary.amount")}</option>
          </Select>
        </Field>
        <Field label={msg("school.bursary.worth")} required>
          <AmountInput value={value} onChange={(e) => setValue(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}
