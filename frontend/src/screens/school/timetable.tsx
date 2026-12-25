"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PreviewButton } from "@/components/documents/preview";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import {
  Alert,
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
import { WeekGrid } from "@/components/week-grid";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { toProblem } from "@/lib/api/problem";
import { type Cover, type Lesson, schoolApi, type Timetable } from "@/lib/api/school/school";
import type { Doc } from "@/lib/documents/document";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { same } from "@/lib/text";
import {
  dayName,
  refresh,
  streamName,
  TeacherSelect,
  useAssignments,
  useGrades,
  useSubjects,
  useTeachers,
} from "./shared";
import { upTo } from "./timetable-new";
import { TimetableBadge } from "./timetables";

export default function TimetableScreen() {
  const code = useScreenTab().params.code ?? "";
  const timetable = useQuery({
    queryKey: ["school", "timetable", code],
    queryFn: () => schoolApi.timetable(code),
  });
  return <QueryState query={timetable}>{(t) => <TimetablePage timetable={t} />}</QueryState>;
}

/** The timetable's code does not say the year; its term's does ("2026-T3"). */
const yearOf = (t: Timetable) => Number(t.termCode.slice(0, 4)) || Number(today().slice(0, 4));

const dialogs = {
  publish: "school.publish",
  arrange: "school.timetable.arrange",
  fill: "school.timetable.fill",
  remove: "common.remove",
} as const;

function TimetablePage({ timetable }: { timetable: Timetable }) {
  const { setTitle, close } = useScreenTab();
  useEffect(() => setTitle(timetable.name), [setTitle, timetable.name]);
  const canManage = useCan("edu.timetable.manage");
  const [dialog, setDialog] = useState<keyof typeof dialogs | null>(null);
  const { code, name, published } = timetable;
  const missing = timetable.unplaced.reduce((sum, u) => sum + u.lessons, 0);
  const run = {
    publish: () => schoolApi.publishTimetable(code),
    // Another start gives another arrangement.
    arrange: () =>
      schoolApi.arrange(code, { seed: Math.floor(Math.random() * 1_000_000), keepExisting: false }),
    fill: () => schoolApi.arrange(code, { keepExisting: true }),
    remove: () => schoolApi.removeTimetable(code),
  };
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {name}
            <TimetableBadge published={published} />
          </span>
        }
        description={code}
        actions={
          canManage &&
          !published && (
            <>
              {(["remove", "arrange"] as const).map((d) => (
                <Button key={d} variant="secondary" onClick={() => setDialog(d)}>
                  {msg(dialogs[d])}
                </Button>
              ))}
              {missing > 0 && (
                <Button variant="secondary" onClick={() => setDialog("fill")}>
                  {msg(dialogs.fill)}
                </Button>
              )}
              <Button onClick={() => setDialog("publish")}>{msg(dialogs.publish)}</Button>
            </>
          )
        }
      />
      {missing > 0 && <Unplaced timetable={timetable} />}
      <Tabs
        tabs={[
          { id: "week", label: msg("school.timetable.week"), content: <Week timetable={timetable} /> },
          { id: "cover", label: msg("school.cover"), content: <CoverTab timetable={timetable} /> },
        ]}
      />
      {dialog && (
        <ActionDialog<unknown>
          open
          onClose={() => setDialog(null)}
          title={`${msg(dialogs[dialog])}: ${name}`}
          description={
            dialog === "remove"
              ? msg("school.timetable.removeBody")
              : dialog === "publish"
                ? msg("school.timetable.publishBody")
                : dialog === "fill"
                  ? msg("school.timetable.fillBody")
                  : msg("school.timetable.arrangeBody")
          }
          submitLabel={msg(dialogs[dialog])}
          danger={dialog === "remove"}
          action={run[dialog]}
          refresh={dialog === "remove" ? [["school", "timetables"]] : refresh}
          onDone={() => dialog === "remove" && close()}
        />
      )}
    </>
  );
}

function Unplaced({ timetable }: { timetable: Timetable }) {
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  return (
    <Alert tone="warning" title={msg("school.timetable.unplaced")} className="mb-6">
      <ul>
        {timetable.unplaced.map((u) => (
          <li key={`${u.streamCode} ${u.subjectCode}`}>
            {msg("school.timetable.unplacedOne", {
              stream: streamName(grades, u.streamCode),
              subject: subjects?.find((s) => s.code === u.subjectCode)?.name ?? u.subjectCode,
              count: u.lessons,
            })}
          </li>
        ))}
      </ul>
    </Alert>
  );
}

interface Place {
  day: number;
  period: number;
}

function Week({ timetable }: { timetable: Timetable }) {
  const { userName } = useWorkspace();
  const canManage = useCan("edu.timetable.manage");
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const year = yearOf(timetable);
  const { data: assignments } = useAssignments(year);
  const queries = useQueryClient();
  const teachers = [...new Map(timetable.lessons.map((l) => [l.staffNo, l.teacherName]))].sort((a, b) =>
    a[1].localeCompare(b[1]),
  );
  const streams = [
    ...new Set([...timetable.requirements, ...timetable.lessons].map((x) => x.streamCode)),
  ].sort();
  // A teacher starts at their own week, everyone else at the first class.
  const me = assignments?.find((a) => same(a.userName, userName))?.staffNo;
  const [chosen, setView] = useState("");
  const view = chosen || (me && teachers.some(([no]) => no === me) ? `t ${me}` : `s ${streams[0] ?? ""}`);
  const id = view.slice(2);
  const byStream = view.startsWith("s");
  const lessons = timetable.lessons.filter((l) => (byStream ? l.streamCode : l.staffNo) === id);
  const [moving, setMoving] = useState<Lesson | null>(null);
  const [adding, setAdding] = useState<Place | null>(null);
  const [selected, setSelected] = useState<Lesson | null>(null);
  const editable = canManage && byStream;
  const subjectName = (code: string) => subjects?.find((s) => s.code === code)?.name ?? code;
  const move = useMutation({
    mutationFn: (to: Place) =>
      schoolApi.moveLesson(timetable.code, {
        streamCode: id,
        day: moving?.day ?? 0,
        period: moving?.period ?? 0,
        toDay: to.day,
        toPeriod: to.period,
      }),
    onSuccess: () => {
      setMoving(null);
      return queries.invalidateQueries({ queryKey: ["school"] });
    },
  });
  const show = (next: string) => {
    setView(next);
    setMoving(null);
    move.reset();
  };
  const heading = byStream ? streamName(grades, id) : (teachers.find(([no]) => no === id)?.[1] ?? id);
  const second = (l: Lesson) => (byStream ? l.teacherName : streamName(grades, l.streamCode));
  const at = (day: number, period: number) => lessons.find((l) => l.day === day && l.period === period);
  const [days, periods] = [upTo(timetable.daysPerWeek), upTo(timetable.periodsPerDay)];
  const paper = (): Doc => ({
    title: heading,
    number: timetable.name,
    fileName: `${timetable.name} ${heading}`,
    mark: timetable.published ? null : msg("school.timetable.draft").toUpperCase(),
    tables: [
      {
        columns: [{ label: msg("school.lesson") }, ...days.map((d) => ({ label: dayName(d) }))],
        rows: periods.map((p) => ({
          cells: [
            String(p),
            ...days.map((d) => {
              const l = at(d, p);
              return l && `${subjectName(l.subjectCode)}, ${second(l)}`;
            }),
          ],
        })),
      },
    ],
  });
  if (streams.length === 0) return <EmptyState title={msg("school.timetable.noLessons")} />;
  const box = "block min-h-14 w-full rounded-md p-2 text-left";
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <Select
          aria-label={msg("common.show")}
          className="min-w-56"
          value={view}
          onChange={(e) => show(e.target.value)}
        >
          <optgroup label={msg("school.streams")}>
            {streams.map((s) => (
              <option key={s} value={`s ${s}`}>
                {streamName(grades, s)}
              </option>
            ))}
          </optgroup>
          <optgroup label={msg("school.teachers")}>
            {teachers.map(([no, name]) => (
              <option key={no} value={`t ${no}`}>
                {name}
              </option>
            ))}
          </optgroup>
        </Select>
        <PreviewButton of={paper} />
      </div>
      {moving && (
        <Alert>
          <span className="flex flex-wrap items-center gap-3">
            {msg("school.timetable.moving", { subject: subjectName(moving.subjectCode) })}
            <Button variant="secondary" size="sm" onClick={() => setMoving(null)}>
              {msg("common.cancel")}
            </Button>
          </span>
        </Alert>
      )}
      <ProblemMessage problem={move.error ? toProblem(move.error) : null} />
      <WeekGrid
        label={heading}
        corner={msg("school.lesson")}
        days={days.map(dayName)}
        times={periods.map(String)}
        cell={(d, p) => {
          const place = { day: d + 1, period: p + 1 };
          const lesson = at(place.day, place.period);
          const text = lesson ? (
            <>
              <span className="block font-medium">{subjectName(lesson.subjectCode)}</span>
              <span className="block text-muted text-xs">{second(lesson)}</span>
            </>
          ) : null;
          if (!editable) return lesson ? <div className={`${box} bg-primary-soft`}>{text}</div> : null;
          const where = `${dayName(place.day)}, ${msg("school.period", { number: place.period })}`;
          const from = moving?.day === place.day && moving.period === place.period;
          return (
            <button
              type="button"
              disabled={move.isPending || from}
              aria-label={
                moving
                  ? msg("school.timetable.moveHere", { where })
                  : lesson
                    ? `${where}: ${subjectName(lesson.subjectCode)}, ${lesson.teacherName}`
                    : msg("school.timetable.addAt", { where })
              }
              onClick={() => {
                if (moving) move.mutate(place);
                else if (lesson) setSelected(lesson);
                else setAdding(place);
              }}
              className={`${box} ${lesson ? "bg-primary-soft hover:outline-2 hover:outline-primary" : "border border-line border-dashed hover:bg-subtle"} ${from ? "opacity-50" : ""}`}
            >
              {text}
            </button>
          );
        }}
      />
      {editable && <p className="text-muted text-sm">{msg("school.timetable.hint")}</p>}
      {adding && (
        <AddLessonDialog timetable={timetable} stream={id} place={adding} onClose={() => setAdding(null)} />
      )}
      {selected && (
        <LessonDialog
          code={timetable.code}
          lesson={selected}
          name={subjectName(selected.subjectCode)}
          onClose={() => setSelected(null)}
          onMove={() => {
            move.reset();
            setMoving(selected);
            setSelected(null);
          }}
        />
      )}
    </div>
  );
}

function LessonDialog({
  code,
  lesson,
  name,
  onClose,
  onMove,
}: {
  code: string;
  lesson: Lesson;
  name: string;
  onClose: () => void;
  onMove: () => void;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${name}, ${dayName(lesson.day)}, ${msg("school.period", { number: lesson.period })}`}
      description={lesson.teacherName}
      submitLabel={msg("common.remove")}
      danger
      action={() => schoolApi.removeLesson(code, lesson)}
      refresh={refresh}
    >
      <Button variant="secondary" onClick={onMove} className="w-full">
        {msg("school.timetable.move")}
      </Button>
    </ActionDialog>
  );
}

function AddLessonDialog({
  timetable,
  stream,
  place,
  onClose,
}: {
  timetable: Timetable;
  stream: string;
  place: Place;
  onClose: () => void;
}) {
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const { data: assignments } = useAssignments(yearOf(timetable));
  const taught = assignments?.filter((a) => a.streamCode === stream && a.subjectCode) ?? [];
  const [subject, setSubject] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.timetable.add")}
      description={`${streamName(grades, stream)}, ${dayName(place.day)}, ${msg("school.period", { number: place.period })}`}
      submitLabel={msg("common.add")}
      action={() =>
        schoolApi.addLesson(timetable.code, { streamCode: stream, subjectCode: subject, ...place })
      }
      refresh={refresh}
    >
      <Field label={msg("school.subject")} required>
        <Select value={subject} onChange={(e) => setSubject(e.target.value)}>
          <option value="">{msg("school.pickSubject")}</option>
          {taught.map((a) => (
            <option key={a.subjectCode} value={a.subjectCode ?? ""}>
              {`${subjects?.find((s) => s.code === a.subjectCode)?.name ?? a.subjectCode}, ${a.teacherName}`}
            </option>
          ))}
        </Select>
      </Field>
    </ActionDialog>
  );
}

/** Who takes the lessons of a teacher who is away. */
function CoverTab({ timetable }: { timetable: Timetable }) {
  const canManage = useCan("edu.timetable.manage");
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const teachers = useTeachers(yearOf(timetable));
  const [date, setDate] = useState(today());
  const [planning, setPlanning] = useState(false);
  const cover = useQuery({
    queryKey: ["school", "cover", timetable.code, date],
    queryFn: () => schoolApi.cover(timetable.code, date),
    enabled: Boolean(date),
  });
  const columns: Column<Cover>[] = [
    { accessorKey: "period", header: msg("school.lesson"), meta: { numeric: true } },
    {
      id: "stream",
      accessorFn: (c) => streamName(grades, c.streamCode),
      header: msg("school.stream"),
      meta: { primary: true },
    },
    {
      id: "subject",
      accessorFn: (c) => subjects?.find((s) => s.code === c.subjectCode)?.name ?? c.subjectCode,
      header: msg("school.subject"),
    },
    {
      id: "away",
      accessorFn: (c) => teachers?.find((t) => t.staffNo === c.absentStaffNo)?.name ?? c.absentStaffNo,
      header: msg("school.cover.away"),
    },
    {
      id: "cover",
      accessorFn: (c) => c.coverName ?? msg("school.cover.nobody"),
      header: msg("school.cover.by"),
      cell: ({ row, getValue }) => (
        <span className={row.original.coverStaffNo ? "" : "font-medium text-danger"}>
          {getValue() as string}
        </span>
      ),
    },
  ];
  return (
    <QueryState query={cover}>
      {(all) => (
        <>
          <DataTable
            label={`${msg("school.cover")} ${date && formatDate(date)}`}
            columns={columns}
            rows={all}
            rowId={(c) => `${c.period} ${c.streamCode}`}
            searchable={false}
            toolbar={
              <>
                <Input
                  type="date"
                  aria-label={msg("school.day")}
                  value={date}
                  onChange={(e) => setDate(e.target.value)}
                />
                {canManage && <Button onClick={() => setPlanning(true)}>{msg("school.cover.plan")}</Button>}
              </>
            }
            empty={<EmptyState title={msg("school.cover.empty")} />}
          />
          {planning && (
            <CoverDialog
              timetable={timetable}
              day={date || today()}
              onClose={() => setPlanning(false)}
              onDone={(from) => setDate(from)}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

function CoverDialog({
  timetable,
  day,
  onClose,
  onDone,
}: {
  timetable: Timetable;
  day: string;
  onClose: () => void;
  onDone: (from: string) => void;
}) {
  const teachers = useTeachers(yearOf(timetable));
  const [staffNo, setStaffNo] = useState("");
  const [from, setFrom] = useState(day);
  const [to, setTo] = useState(day);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.cover.plan")}
      description={msg("school.cover.body")}
      submitLabel={msg("school.cover.plan")}
      action={() => schoolApi.planCover(timetable.code, { staffNo, from, to })}
      refresh={refresh}
      onDone={() => onDone(from)}
    >
      <Field label={msg("school.cover.away")} required>
        <TeacherSelect teachers={teachers} value={staffNo} onChange={setStaffNo} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("common.from")} required>
          <Input type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
        </Field>
        <Field label={msg("common.to")} required>
          <Input type="date" min={from} value={to} onChange={(e) => setTo(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}
