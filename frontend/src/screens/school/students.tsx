"use client";

import { ArrowUpFromLine, Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ImportButton } from "@/components/import-button";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  PageHeader,
  YearSelect,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Grade, type Student, schoolApi } from "@/lib/api/school/school";
import { msg } from "@/lib/i18n/msg";
import { paths, refresh, StreamSelect, streamName, thisYear, useGrades, useStudents } from "./shared";
import { StudentDialog } from "./student-dialogs";

export function StudentBadge({ student }: { student: Pick<Student, "status"> }) {
  return (
    <Badge tone={student.status === "Active" ? "success" : "neutral"}>
      {msg(`school.student.${student.status}`)}
    </Badge>
  );
}

const columnsOf = (grades: Grade[] | undefined): Column<Student>[] => [
  { accessorKey: "fullName", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "admissionNo", header: msg("school.admissionNo") },
  {
    id: "stream",
    accessorFn: (s) => (s.streamCode ? streamName(grades, s.streamCode) : ""),
    header: msg("school.stream"),
  },
  { accessorKey: "guardianName", header: msg("school.guardian") },
  { accessorKey: "guardianPhone", header: msg("school.phone") },
  {
    id: "status",
    accessorFn: (s) => msg(`school.student.${s.status}`),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StudentBadge student={row.original} />,
  },
];

export default function StudentsScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("edu.students.manage");
  const [year, setYear] = useState(thisYear());
  const [stream, setStream] = useState("");
  const [dialog, setDialog] = useState<"admit" | "promote" | null>(null);
  const [promoted, setPromoted] = useState<Promotion | null>(null);
  const students = useStudents(year);
  const { data: grades } = useGrades();
  return (
    <>
      <PageHeader
        title={msg("menu.edu.students")}
        description={msg("school.students.intro")}
        actions={
          canManage && (
            <>
              <ImportButton list={paths.students} />
              <Button variant="secondary" onClick={() => setDialog("promote")}>
                <ArrowUpFromLine aria-hidden />
                {msg("school.promote")}
              </Button>
              <Button onClick={() => setDialog("admit")}>
                <Plus aria-hidden />
                {msg("school.admit")}
              </Button>
            </>
          )
        }
      />
      {promoted && <PromotedAlert result={promoted} />}
      <QueryState query={students}>
        {(all) => (
          <DataTable
            label={msg("menu.edu.students")}
            columns={columnsOf(grades)}
            rows={stream ? all.filter((s) => s.streamCode === stream) : all}
            rowId={(s) => s.admissionNo}
            onRowClick={(s) => open(`${paths.students}/${encodeURIComponent(s.admissionNo)}`)}
            toolbar={
              <>
                <YearSelect ahead value={year} onChange={setYear} />
                <StreamSelect
                  aria-label={msg("school.stream")}
                  grades={grades}
                  value={stream}
                  onChange={setStream}
                  none={msg("school.allStreams")}
                />
              </>
            }
            empty={<EmptyState title={msg(stream ? "school.students.none" : "school.students.empty")} />}
          />
        )}
      </QueryState>
      {dialog === "admit" && (
        <StudentDialog
          onClose={() => setDialog(null)}
          onDone={(s) => open(`${paths.students}/${encodeURIComponent(s.admissionNo)}`)}
        />
      )}
      {dialog === "promote" && (
        <PromoteDialog
          year={year}
          last={grades?.filter((g) => g.isActive).at(-1)?.name ?? ""}
          onClose={() => setDialog(null)}
          onDone={setPromoted}
        />
      )}
    </>
  );
}

type Promotion = Awaited<ReturnType<typeof schoolApi.promote>>;

/** Everyone one grade up for the new year; the last grade graduates. */
function PromoteDialog({
  year,
  last,
  onClose,
  onDone,
}: {
  year: number;
  last: string;
  onClose: () => void;
  onDone: (result: Promotion) => void;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.promote.title", { from: year, to: year + 1 })}
      description={msg("school.promote.body", { grade: last })}
      submitLabel={msg("school.promote")}
      danger
      action={() => schoolApi.promote(year)}
      refresh={refresh}
      onDone={onDone}
    />
  );
}

function PromotedAlert({ result }: { result: Promotion }) {
  return (
    <Alert
      tone={result.unplaced.length ? "warning" : "success"}
      title={msg("school.promoted.title", { year: result.toYear })}
      className="mb-6"
    >
      <p>{msg("school.promoted", { promoted: result.promoted, graduated: result.graduated })}</p>
      {result.unplaced.length > 0 && (
        <p>{msg("school.unplaced", { students: result.unplaced.join(", ") })}</p>
      )}
    </Alert>
  );
}
