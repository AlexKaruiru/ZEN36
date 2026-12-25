"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { EntryTable } from "@/components/entry-table";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Button,
  Card,
  CardFooter,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  type Segment,
  Segmented,
  Tabs,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Attendance, type AttendanceSummary, type Register, schoolApi } from "@/lib/api/school/school";
import { formatDate, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull, same } from "@/lib/text";
import { StreamSelect, streamName, useAssignments, useGrades, WithTerm } from "./shared";

/** The class of today's class teacher, so their register opens at once. */
function useOwnStream(year: number): string {
  const { userName } = useWorkspace();
  const { data } = useAssignments(year);
  return data?.find((a) => !a.subjectCode && same(a.userName, userName))?.streamCode ?? "";
}

export default function AttendanceScreen() {
  const canTake = useCan("edu.attendance.take");
  const register = { id: "register", label: msg("school.register"), content: <DayRegister /> };
  const summary = { id: "summary", label: msg("school.summary"), content: <Summary /> };
  return (
    <>
      <PageHeader title={msg("menu.edu.attendance")} description={msg("school.attendance.intro")} />
      <Tabs tabs={canTake ? [register, summary] : [summary, register]} />
    </>
  );
}

function DayRegister() {
  const [date, setDate] = useState(today());
  const own = useOwnStream(Number(date.slice(0, 4)));
  const [chosen, setStream] = useState("");
  const stream = chosen || own;
  const { data: grades } = useGrades();
  const register = useQuery({
    queryKey: ["school", "register", stream, date],
    queryFn: () => schoolApi.register(stream, date),
    enabled: Boolean(stream && date),
  });
  return (
    <div className="max-w-4xl space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("school.stream")}>
          <StreamSelect grades={grades} value={stream} onChange={setStream} none={msg("school.pickStream")} />
        </Field>
        <Field label={msg("school.day")}>
          <Input type="date" max={today()} value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
      </div>
      {stream && date ? (
        <QueryState query={register}>
          {(r) =>
            r.students.length ? (
              <RegisterForm
                key={`${r.streamCode} ${r.date}`}
                register={r}
                name={streamName(grades, stream)}
              />
            ) : (
              <EmptyState title={msg("school.stream.noStudents")} />
            )
          }
        </QueryState>
      ) : (
        <EmptyState title={msg("school.pickStreamFirst")} />
      )}
    </div>
  );
}

const marks: Segment<Attendance>[] = [
  { value: "Present", label: msg("school.mark.Present"), tone: "success" },
  { value: "Late", label: msg("school.mark.Late"), tone: "warning" },
  { value: "Absent", label: msg("school.mark.Absent"), tone: "danger" },
  { value: "Excused", label: msg("school.mark.Excused") },
];

/** Everyone is present until said otherwise: only the few who are not need a click. */
function RegisterForm({ register, name }: { register: Register; name: string }) {
  const { setUnsaved } = useScreenTab();
  const canTake = useCan("edu.attendance.take");
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const taken = register.notMarked < register.students.length;
  const [lines, setLines] = useState(() =>
    register.students.map((s) => ({ ...s, status: s.status ?? "Present", note: s.note ?? "" })),
  );
  const change = (no: string, part: Partial<(typeof lines)[number]>) =>
    setLines((all) => all.map((l) => (l.admissionNo === no ? { ...l, ...part } : l)));
  const away = lines.filter((l) => l.status === "Absent" || l.status === "Excused").length;
  const save = run(async () => {
    await schoolApi.takeRegister({
      streamCode: register.streamCode,
      date: register.date,
      marks: lines.map((l) => ({ admissionNo: l.admissionNo, status: l.status, note: orNull(l.note) })),
    });
    setUnsaved(false);
    toast.success(msg("school.register.saved", { stream: name, date: formatDate(register.date) }));
    await queries.invalidateQueries({ queryKey: ["school"] });
  });
  return (
    <form onSubmit={save} className="space-y-4">
      {!taken && <Alert>{msg("school.register.notTaken")}</Alert>}
      <Card>
        <EntryTable
          label={msg("school.register")}
          first={msg("school.student")}
          columns={[msg("ledger.col.status"), msg("ledger.col.memo")]}
          rows={lines.map((l) => ({
            id: l.admissionNo,
            name: l.name,
            hint: l.admissionNo,
            cells: [
              <Segmented
                key="status"
                label={l.name}
                options={marks}
                value={l.status}
                disabled={!canTake}
                onChange={(status) => change(l.admissionNo, { status })}
              />,
              l.status === "Present" ? null : (
                <Input
                  key="note"
                  aria-label={msg("school.register.note", { name: l.name })}
                  value={l.note}
                  maxLength={200}
                  disabled={!canTake}
                  className="min-w-32"
                  onChange={(e) => change(l.admissionNo, { note: e.target.value })}
                />
              ),
            ],
          }))}
        />
        <CardFooter className="sm:items-center">
          <span className="text-muted text-sm sm:mr-auto">
            {msg("school.register.count", { here: lines.length - away, all: lines.length })}
          </span>
          {canTake && (
            <Button type="submit" loading={busy}>
              {msg("school.register.save")}
            </Button>
          )}
        </CardFooter>
      </Card>
      <ProblemMessage problem={problem} />
    </form>
  );
}

const count = (key: "days" | "present" | "late" | "absent" | "excused", header: string) =>
  ({ accessorKey: key, header, meta: { numeric: true } }) satisfies Column<AttendanceSummary>;

function Summary() {
  const { data: grades } = useGrades();
  const [stream, setStream] = useState("");
  const columns: Column<AttendanceSummary>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "admissionNo", header: msg("school.admissionNo") },
    { id: "stream", accessorFn: (a) => streamName(grades, a.streamCode), header: msg("school.stream") },
    {
      accessorKey: "rate",
      header: msg("school.rate"),
      meta: { numeric: true },
      cell: ({ row }) => (row.original.days ? `${formatNumber(row.original.rate)} %` : ""),
    },
    count("days", msg("school.days")),
    count("present", msg("school.mark.Present")),
    count("late", msg("school.mark.Late")),
    count("absent", msg("school.mark.Absent")),
    count("excused", msg("school.mark.Excused")),
  ];
  return (
    <WithTerm>
      {(term, select) => (
        <SummaryTable
          term={term.code}
          columns={columns}
          stream={stream}
          toolbar={
            <>
              {select}
              <StreamSelect
                aria-label={msg("school.stream")}
                grades={grades}
                value={stream}
                onChange={setStream}
                none={msg("school.allStreams")}
              />
            </>
          }
        />
      )}
    </WithTerm>
  );
}

function SummaryTable({
  term,
  stream,
  columns,
  toolbar,
}: {
  term: string;
  stream: string;
  columns: Column<AttendanceSummary>[];
  toolbar: ReactNode;
}) {
  const summary = useQuery({
    queryKey: ["school", "attendance", term],
    queryFn: () => schoolApi.attendance(term, {}),
  });
  return (
    <QueryState query={summary}>
      {(all) => (
        <DataTable
          label={msg("school.summary")}
          columns={columns}
          rows={stream ? all.filter((a) => a.streamCode === stream) : all}
          rowId={(a) => a.admissionNo}
          toolbar={toolbar}
          empty={<EmptyState title={msg("school.attendance.none")} />}
        />
      )}
    </QueryState>
  );
}
