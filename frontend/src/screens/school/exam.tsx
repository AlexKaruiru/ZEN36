"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  PageHeader,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type ExamDetail, type ExamSheet, schoolApi } from "@/lib/api/school/school";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { ExamDialog } from "./exams";
import {
  PublishedBadge,
  paths,
  refresh,
  StreamSelect,
  streamName,
  useGrades,
  useScales,
  useSubjects,
  useTerms,
} from "./shared";

export default function ExamScreen() {
  const code = useScreenTab().params.code ?? "";
  const exam = useQuery({ queryKey: ["school", "exam", code], queryFn: () => schoolApi.exam(code) });
  return <QueryState query={exam}>{(e) => <ExamPage detail={e} />}</QueryState>;
}

type Dialog = "edit" | "publish" | "reopen" | "remove";

function ExamPage({ detail: { exam, sheets } }: { detail: ExamDetail }) {
  const { setTitle, close } = useScreenTab();
  useEffect(() => setTitle(exam.name), [setTitle, exam.name]);
  const { open } = useWorkspace();
  const canManage = useCan("edu.exams.manage");
  const canPublish = useCan("edu.exams.publish");
  const seesResults = useCan("edu.results.view");
  const { data: terms } = useTerms();
  const { data: scales } = useScales();
  const [dialog, setDialog] = useState<Dialog | null>(null);
  const missing = sheets.reduce((sum, s) => sum + Math.max(0, s.students - s.entered), 0);
  const noMarks = sheets.every((s) => s.entered === 0);
  const action = (id: Dialog, text: string, primary = false) => (
    <Button variant={primary ? "primary" : "secondary"} onClick={() => setDialog(id)}>
      {text}
    </Button>
  );
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {exam.name}
            <PublishedBadge published={exam.published} />
          </span>
        }
        description={exam.code}
        actions={
          <>
            {canManage && !exam.published && noMarks && action("remove", msg("common.remove"))}
            {canManage && !exam.published && action("edit", msg("common.edit"))}
            {(seesResults || canManage) && !noMarks && (
              <Button
                variant="secondary"
                onClick={() => open(`${paths.results}/${encodeURIComponent(exam.code)}`)}
              >
                {msg("school.results")}
              </Button>
            )}
            {canPublish &&
              (exam.published
                ? action("reopen", msg("school.reopen"))
                : action("publish", msg("school.publish"), true))}
          </>
        }
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts
              items={[
                {
                  label: msg("school.term"),
                  value: terms?.find((t) => t.code === exam.termCode)?.name ?? exam.termCode,
                },
                { label: msg("school.satOn"), value: formatDate(exam.satOn) },
                { label: msg("school.outOf"), value: formatNumber(exam.outOf) },
                {
                  label: msg("school.scale"),
                  value: scales?.find((s) => s.code === exam.scaleCode)?.name ?? exam.scaleCode,
                },
                { label: msg("school.publishedBy"), value: exam.publishedBy },
              ]}
            />
          </CardBody>
        </Card>
        <Sheets code={exam.code} sheets={sheets} published={exam.published} />
      </div>
      {dialog === "edit" && <ExamDialog exam={exam} onClose={() => setDialog(null)} />}
      {dialog && dialog !== "edit" && (
        <ExamAction
          kind={dialog}
          name={exam.name}
          code={exam.code}
          missing={missing}
          onClose={() => setDialog(null)}
          onRemoved={close}
        />
      )}
    </>
  );
}

function ExamAction({
  kind,
  name,
  code,
  missing,
  onClose,
  onRemoved,
}: {
  kind: Exclude<Dialog, "edit">;
  name: string;
  code: string;
  /** Marks not entered yet. */
  missing: number;
  onClose: () => void;
  onRemoved: () => void;
}) {
  const texts = {
    publish: {
      title: msg("school.publish.title", { name }),
      body: missing ? msg("school.publish.missing", { count: missing }) : msg("school.publish.body"),
      label: msg("school.publish"),
      run: () => schoolApi.publishExam(code),
    },
    reopen: {
      title: msg("school.reopen.title", { name }),
      body: msg("school.reopen.body"),
      label: msg("school.reopen"),
      run: () => schoolApi.reopenExam(code),
    },
    remove: {
      title: msg("common.removeOne", { name }),
      body: msg("school.exam.remove"),
      label: msg("common.remove"),
      run: () => schoolApi.removeExam(code),
    },
  }[kind];
  return (
    <ActionDialog<unknown>
      open
      onClose={onClose}
      title={texts.title}
      description={texts.body}
      submitLabel={texts.label}
      danger={kind === "remove"}
      action={texts.run}
      // The exam itself is gone: asking for it again would only say so.
      refresh={kind === "remove" ? [["school", "exams"]] : refresh}
      onDone={() => kind === "remove" && onRemoved()}
    />
  );
}

/** One line for every subject taught in a class, with how far its marks are. */
function Sheets({ code, sheets, published }: { code: string; sheets: ExamSheet[]; published: boolean }) {
  const { open } = useWorkspace();
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const [stream, setStream] = useState("");
  const [mine, setMine] = useState(false);
  const some = sheets.some((s) => s.canEnter) && sheets.some((s) => !s.canEnter);
  const columns: Column<ExamSheet>[] = [
    {
      id: "stream",
      accessorFn: (s) => streamName(grades, s.streamCode),
      header: msg("school.stream"),
      meta: { primary: true },
    },
    {
      id: "subject",
      accessorFn: (s) => subjects?.find((x) => x.code === s.subjectCode)?.name ?? s.subjectCode,
      header: msg("school.subject"),
    },
    { accessorKey: "teacherName", header: msg("school.teacher") },
    {
      id: "entered",
      accessorFn: (s) => msg("school.marks.of", { entered: s.entered, all: s.students }),
      header: msg("school.marks"),
      cell: ({ row, getValue }) => {
        const { entered, students } = row.original;
        return (
          <Badge tone={entered >= students ? "success" : entered ? "warning" : "neutral"}>
            {getValue() as string}
          </Badge>
        );
      },
    },
    {
      id: "enter",
      header: msg("common.action"),
      enableSorting: false,
      cell: ({ row: { original: s } }) =>
        s.canEnter && (
          <Button
            variant="ghost"
            size="sm"
            onClick={() =>
              open(
                `${paths.exams}/${encodeURIComponent(code)}/${encodeURIComponent(s.streamCode)}/${encodeURIComponent(s.subjectCode)}`,
              )
            }
          >
            {msg(published ? "school.marks.see" : "school.marks.enter")}
          </Button>
        ),
    },
  ];
  return (
    <DataTable
      label={msg("school.sheets")}
      columns={columns}
      rows={sheets.filter((s) => (!stream || s.streamCode === stream) && (!mine || s.canEnter))}
      rowId={(s) => `${s.streamCode} ${s.subjectCode}`}
      toolbar={
        <>
          {some && (
            <Button
              variant={mine ? "primary" : "secondary"}
              aria-pressed={mine}
              onClick={() => setMine(!mine)}
            >
              {msg("school.sheets.mine")}
            </Button>
          )}
          <StreamSelect
            aria-label={msg("school.stream")}
            grades={grades}
            value={stream}
            onChange={setStream}
            none={msg("school.allStreams")}
          />
        </>
      }
      empty={<EmptyState title={msg("school.sheets.empty")} description={msg("school.sheets.emptyBody")} />}
    />
  );
}
