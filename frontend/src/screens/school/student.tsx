"use client";

import { useQuery } from "@tanstack/react-query";
import { type ReactNode, useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Attachments } from "@/components/documents/attachments";
import { PreviewButton } from "@/components/documents/preview";
import { receivables } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  Checkbox,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
  Section,
  Tabs,
  TextLink,
} from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Student, schoolApi, type Term } from "@/lib/api/school/school";
import type { Doc } from "@/lib/documents/document";
import { formatDate, formatMoney, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh, streamName, useGrades, useSchoolChoices, WithTerm } from "./shared";
import { LeaveDialog, MoveDialog, StudentDialog } from "./student-dialogs";
import { StudentBadge } from "./students";

export default function StudentScreen() {
  const no = useScreenTab().params.no ?? "";
  const student = useQuery({ queryKey: ["school", "student", no], queryFn: () => schoolApi.student(no) });
  return <QueryState query={student}>{(s) => <StudentPage student={s} />}</QueryState>;
}

function StudentPage({ student }: { student: Student }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(student.fullName), [setTitle, student.fullName]);
  const canManage = useCan("edu.students.manage");
  const seesCustomer = useCan("fin.ar.view");
  const { data: grades } = useGrades();
  const [dialog, setDialog] = useState<"edit" | "move" | "leave" | null>(null);
  const close = () => setDialog(null);
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {student.fullName}
            <StudentBadge student={student} />
          </span>
        }
        description={student.admissionNo}
        actions={
          canManage && (
            <>
              {student.status === "Active" && (
                <>
                  <Button variant="secondary" onClick={() => setDialog("leave")}>
                    {msg("school.leave")}
                  </Button>
                  <Button variant="secondary" onClick={() => setDialog("move")}>
                    {msg("school.move")}
                  </Button>
                </>
              )}
              <Button variant="secondary" onClick={() => setDialog("edit")}>
                {msg("common.edit")}
              </Button>
            </>
          )
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("school.stream"),
                  value: student.streamCode && `${streamName(grades, student.streamCode)}, ${student.year}`,
                },
                { label: msg("school.guardian"), value: student.guardianName },
                { label: msg("school.phone"), value: student.guardianPhone },
                { label: msg("school.email"), value: student.guardianEmail },
                {
                  label: msg("school.gender"),
                  value:
                    student.gender &&
                    msg(student.gender === "F" ? "school.gender.one.F" : "school.gender.one.M"),
                },
                { label: msg("school.birth"), value: student.dateOfBirth && formatDate(student.dateOfBirth) },
                { label: msg("school.admittedOn"), value: formatDate(student.admittedOn) },
                { label: msg("school.lastDay"), value: student.leftOn && formatDate(student.leftOn) },
              ]}
            />
          </CardBody>
        </Card>
        <Tabs
          tabs={[
            {
              id: "fees",
              label: msg("menu.edu.fees"),
              content: <Fees student={student} seesCustomer={seesCustomer} />,
            },
            {
              id: "attendance",
              label: msg("menu.edu.attendance"),
              content: <Attendance no={student.admissionNo} />,
            },
          ]}
        />
        <Attachments record={{ module: "edu", recordType: "edu.student", recordId: student.admissionNo }} />
      </div>
      {dialog === "edit" && <StudentDialog student={student} onClose={close} />}
      {dialog === "move" && <MoveDialog student={student} onClose={close} />}
      {dialog === "leave" && <LeaveDialog student={student} onClose={close} />}
    </>
  );
}

type Statement = Awaited<ReturnType<typeof schoolApi.statement>>;

/** One row per thing charged; what a bursary took off is in the invoice's own amount. */
interface Charge {
  id: string;
  term: string;
  invoice: string;
  day: string;
  item: string;
  amount: number;
}

const chargesOf = (s: Statement): Charge[] =>
  s.invoices.flatMap((i) =>
    i.items.map((item) => ({
      id: `${i.termCode} ${i.sequence} ${item.description}`,
      term: i.termCode,
      invoice: i.invoiceNumber || msg("school.fees.bursaryAll"),
      day: today(new Date(i.billedAt)),
      item: item.description,
      amount: item.charged,
    })),
  );

const chargeColumns: Column<Charge>[] = [
  { accessorKey: "item", header: msg("doc.line"), meta: { primary: true } },
  { accessorKey: "term", header: msg("school.term") },
  { accessorKey: "invoice", header: msg("school.invoice") },
  { accessorKey: "day", header: msg("school.billedOn"), cell: ({ row }) => formatDate(row.original.day) },
  {
    accessorKey: "amount",
    header: msg("file.charged"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
];

const statementPaper = (s: Statement, currency: string | null | undefined): Doc => ({
  title: msg("school.fees.statement"),
  fileName: `${msg("school.fees.statement")} ${s.admissionNo}`,
  facts: [
    { label: msg("school.student"), value: s.name },
    { label: msg("school.admissionNo"), value: s.admissionNo },
    { label: msg("doc.currency"), value: currency },
  ],
  tables: [
    {
      columns: [
        { label: msg("doc.line") },
        { label: msg("school.term") },
        { label: msg("school.invoice") },
        { label: msg("school.billedOn"), kind: "date" },
        { label: msg("file.charged"), kind: "money" },
      ],
      rows: chargesOf(s).map((c) => ({ cells: [c.item, c.term, c.invoice, c.day, c.amount] })),
      total: [msg("ledger.col.total"), null, null, null, s.billed],
    },
  ],
  notes: [s.discount > 0 && msg("school.fees.discounted", { amount: formatMoney(s.discount) })].map(
    (n) => n || null,
  ),
});

function Fees({ student, seesCustomer }: { student: Student; seesCustomer: boolean }) {
  const no = student.admissionNo;
  const { data: choices } = useSchoolChoices();
  const statement = useQuery({
    queryKey: ["school", "statement", no],
    queryFn: () => schoolApi.statement(no),
  });
  return (
    <div className="space-y-6">
      <QueryState query={statement}>
        {(s) => (
          <div className="space-y-4">
            <Card>
              <CardBody className="flex flex-wrap items-end justify-between gap-4">
                <Facts
                  items={[
                    { label: msg("file.charged"), value: formatMoney(s.billed) },
                    { label: msg("school.bursaries"), value: s.discount > 0 && formatMoney(s.discount) },
                  ]}
                />
                <div className="flex flex-wrap items-center gap-3">
                  {seesCustomer && s.invoices.length > 0 && (
                    <TextLink asChild>
                      <ScreenLink href={`${receivables.paths.parties}/${s.customerCode}`}>
                        {msg("school.fees.payments")}
                      </ScreenLink>
                    </TextLink>
                  )}
                  <PreviewButton of={() => statementPaper(s, choices?.currencyCode)} />
                </div>
              </CardBody>
            </Card>
            <DataTable
              label={msg("school.fees.charges")}
              columns={chargeColumns}
              rows={chargesOf(s)}
              rowId={(c) => c.id}
              searchable={false}
              preview={false}
              empty={<EmptyState title={msg("school.fees.notBilled")} />}
            />
          </div>
        )}
      </QueryState>
      <WithTerm>{(term, select) => <Options student={student} term={term} select={select} />}</WithTerm>
    </div>
  );
}

/** The backend knows extras by their name in capitals. */
const readable = (name: string) => name.charAt(0).toUpperCase() + name.slice(1).toLowerCase();

/** The charges a family chooses: transport, lunch. */
function Options({ student, term, select }: { student: Student; term: Term; select: ReactNode }) {
  const canManage = useCan("edu.fees.manage");
  const [changing, setChanging] = useState(false);
  const options = useQuery({
    queryKey: ["school", "options", term.code, student.admissionNo],
    queryFn: () => schoolApi.options(term.code, student.admissionNo),
  });
  return (
    <Section title={msg("school.options")} description={msg("school.options.body")} actions={select}>
      <QueryState query={options}>
        {(o) => (
          <Card>
            <CardBody className="flex flex-wrap items-center justify-between gap-3">
              <p className={o.taken.length ? "" : "text-muted"}>
                {o.available.length === 0
                  ? msg("school.options.none")
                  : o.taken.map(readable).join(", ") || msg("school.options.taken0")}
              </p>
              {canManage && o.available.length > 0 && student.status === "Active" && (
                <Button variant="secondary" size="sm" onClick={() => setChanging(true)}>
                  {msg("school.options.change")}
                </Button>
              )}
            </CardBody>
            {changing && (
              <OptionsDialog
                options={o}
                title={msg("school.options.title", { name: student.fullName, term: term.name })}
                onClose={() => setChanging(false)}
              />
            )}
          </Card>
        )}
      </QueryState>
    </Section>
  );
}

function OptionsDialog({
  options,
  title,
  onClose,
}: {
  options: Awaited<ReturnType<typeof schoolApi.options>>;
  title: string;
  onClose: () => void;
}) {
  const [items, setItems] = useState(options.taken);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={title}
      description={msg("school.options.changeBody")}
      submitLabel={msg("common.save")}
      action={() =>
        schoolApi.setOptions({ termCode: options.termCode, admissionNo: options.admissionNo, items })
      }
      refresh={refresh}
    >
      {options.available.map((name) => (
        <Checkbox
          key={name}
          label={readable(name)}
          checked={items.includes(name)}
          onCheckedChange={(on) => setItems(on ? [...items, name] : items.filter((i) => i !== name))}
        />
      ))}
    </ActionDialog>
  );
}

function Attendance({ no }: { no: string }) {
  return (
    <WithTerm>
      {(term, select) => (
        <div className="space-y-4">
          <div className="max-w-xs">{select}</div>
          <AttendanceFacts no={no} term={term.code} />
        </div>
      )}
    </WithTerm>
  );
}

function AttendanceFacts({ no, term }: { no: string; term: string }) {
  const summary = useQuery({
    queryKey: ["school", "attendance", term, no],
    queryFn: () => schoolApi.attendance(term, { student: no }),
  });
  return (
    <QueryState query={summary}>
      {([a]) =>
        a?.days ? (
          <Card>
            <CardBody>
              <Facts
                items={[
                  { label: msg("school.rate"), value: `${formatNumber(a.rate)} %` },
                  { label: msg("school.days"), value: formatNumber(a.days) },
                  { label: msg("school.mark.Present"), value: formatNumber(a.present) },
                  { label: msg("school.mark.Late"), value: formatNumber(a.late) },
                  { label: msg("school.mark.Absent"), value: formatNumber(a.absent) },
                  { label: msg("school.mark.Excused"), value: formatNumber(a.excused) },
                ]}
              />
            </CardBody>
          </Card>
        ) : (
          <EmptyState title={msg("school.attendance.none")} />
        )
      }
    </QueryState>
  );
}
