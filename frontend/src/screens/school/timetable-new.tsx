"use client";

import { useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { ProblemMessage } from "@/components/problem-message";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardFooter,
  Checkbox,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { schoolApi } from "@/lib/api/school/school";
import { msg } from "@/lib/i18n/msg";
import {
  currentTerm,
  dayName,
  paths,
  streamName,
  TeacherSelect,
  TermSelect,
  useAssignments,
  useGrades,
  useSubjects,
  useTeachers,
  useTerms,
} from "./shared";

interface Unavailable {
  id: number;
  staffNo: string;
  day: string;
  /** "" for the whole day. */
  period: string;
}

export const upTo = (count: number) => Array.from({ length: Math.max(0, count) }, (_, i) => i + 1);

/** The week's shape, how many lessons each class gets, and when teachers cannot; the lessons are then placed without clashes. */
export default function NewTimetableScreen() {
  const { setUnsaved, close } = useScreenTab();
  const { open } = useWorkspace();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const { data: terms } = useTerms();
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const [form, setForm] = useState({ name: "", code: "", term: "" });
  const [shape, setShape] = useState({ days: "5", periods: "8", subject: "2", teacher: "0" });
  const [usual, setUsual] = useState("5");
  /** Only what differs from the usual number. */
  const [lessons, setLessons] = useState<Record<string, string>>({});
  const [unavailable, setUnavailable] = useState<Unavailable[]>([]);
  const [arrange, setArrange] = useState(true);
  const term = terms?.find((t) => t.code === form.term) ?? (terms && currentTerm(terms));
  const assignments = useAssignments(term?.year ?? 0);
  const teachers = useTeachers(term?.year ?? 0);
  const taught = (assignments.data ?? []).filter((a) => a.subjectCode);
  const streams = [...new Set(taught.map((a) => a.streamCode))];
  const [days, periods] = [Number(shape.days), Number(shape.periods)];
  const countOf = (stream: string, subject: string) => lessons[`${stream} ${subject}`] ?? usual;
  const totalOf = (stream: string) =>
    taught
      .filter((a) => a.streamCode === stream)
      .reduce((sum, a) => sum + (Number(countOf(stream, a.subjectCode ?? "")) || 0), 0);
  const full = streams.some((s) => totalOf(s) > days * periods);
  const changeLine = (id: number, part: Partial<Unavailable>) =>
    setUnavailable((all) => all.map((u) => (u.id === id ? { ...u, ...part } : u)));

  const save = run(async () => {
    const made = await schoolApi.addTimetable({
      code: form.code,
      name: form.name,
      termCode: term?.code ?? "",
      daysPerWeek: days,
      periodsPerDay: periods,
      maxSubjectPerDay: Number(shape.subject),
      teacherMaxPerDay: Number(shape.teacher),
      requirements: taught
        .map((a) => ({
          streamCode: a.streamCode,
          subjectCode: a.subjectCode ?? "",
          lessonsPerWeek: Number(countOf(a.streamCode, a.subjectCode ?? "")),
        }))
        .filter((r) => r.lessonsPerWeek > 0),
      unavailable: unavailable
        .filter((u) => u.staffNo)
        .map((u) => ({
          staffNo: u.staffNo,
          day: Number(u.day),
          period: u.period ? Number(u.period) : null,
        })),
      autoGenerate: arrange,
    });
    setUnsaved(false);
    toast.success(msg("party.saved", { name: made.name }));
    await queries.invalidateQueries({ queryKey: ["school"] });
    close();
    open(`${paths.timetable}/${encodeURIComponent(made.code)}`);
  });

  const number = (key: keyof typeof shape, label: string, min: number, max: number, hint?: string) => (
    <Field label={label} required hint={hint}>
      <Input
        type="number"
        min={min}
        max={max}
        value={shape[key]}
        onChange={(e) => setShape({ ...shape, [key]: e.target.value })}
      />
    </Field>
  );
  return (
    <>
      <PageHeader title={msg("school.timetable.new")} description={msg("school.timetable.newBody")} />
      <form onSubmit={save} className="max-w-4xl space-y-6">
        <Card>
          <CardBody className="grid gap-4 sm:grid-cols-3">
            <Field label={msg("ledger.col.name")} required>
              <Input
                value={form.name}
                maxLength={100}
                onChange={(e) => setForm({ ...form, name: e.target.value })}
              />
            </Field>
            <Field label={msg("ledger.col.code")} required>
              <Input
                value={form.code}
                maxLength={30}
                onChange={(e) => setForm({ ...form, code: e.target.value })}
              />
            </Field>
            <Field label={msg("school.term")} required>
              <TermSelect
                terms={terms}
                value={term?.code ?? ""}
                onChange={(code) => setForm({ ...form, term: code })}
              />
            </Field>
            {number("days", msg("school.timetable.days"), 1, 6)}
            {number("periods", msg("school.timetable.periods"), 1, 14)}
            {number("subject", msg("school.timetable.maxSubject"), 1, 14)}
            {number("teacher", msg("school.timetable.maxTeacher"), 0, 14, msg("school.timetable.noLimit"))}
          </CardBody>
        </Card>

        <Section title={msg("school.timetable.lessons")} description={msg("school.timetable.lessonsBody")}>
          {assignments.data && taught.length === 0 ? (
            <Alert tone="warning">{msg("school.teachers.first")}</Alert>
          ) : (
            <div className="space-y-4">
              <Field label={msg("school.timetable.usual")} className="max-w-40">
                <Input
                  type="number"
                  min={0}
                  max={40}
                  value={usual}
                  onChange={(e) => setUsual(e.target.value)}
                />
              </Field>
              {streams.map((stream) => (
                <Card key={stream}>
                  <CardBody>
                    <fieldset>
                      <legend className="font-medium">{streamName(grades, stream)}</legend>
                      <p
                        className={
                          totalOf(stream) > days * periods ? "text-danger text-sm" : "text-muted text-sm"
                        }
                      >
                        {msg("school.timetable.used", { used: totalOf(stream), all: days * periods })}
                      </p>
                      <div className="mt-3 grid gap-4 sm:grid-cols-3 lg:grid-cols-4">
                        {taught
                          .filter((a) => a.streamCode === stream)
                          .map((a) => {
                            const subject = a.subjectCode ?? "";
                            return (
                              <Field
                                key={subject}
                                label={subjects?.find((s) => s.code === subject)?.name ?? subject}
                                hint={a.teacherName}
                              >
                                <Input
                                  type="number"
                                  min={0}
                                  max={40}
                                  value={countOf(stream, subject)}
                                  onChange={(e) =>
                                    setLessons({ ...lessons, [`${stream} ${subject}`]: e.target.value })
                                  }
                                />
                              </Field>
                            );
                          })}
                      </div>
                    </fieldset>
                  </CardBody>
                </Card>
              ))}
            </div>
          )}
        </Section>

        <Section
          title={msg("school.timetable.unavailable")}
          description={msg("school.timetable.unavailableBody")}
        >
          <div className="space-y-2">
            {unavailable.map((u, i) => (
              <div key={u.id} className="grid grid-cols-[1fr_1fr_auto] gap-2 sm:grid-cols-[2fr_1fr_1fr_auto]">
                <div className="col-span-3 sm:col-span-1">
                  <TeacherSelect
                    aria-label={`${msg("school.teacher")} ${i + 1}`}
                    teachers={teachers}
                    value={u.staffNo}
                    onChange={(staffNo) => changeLine(u.id, { staffNo })}
                  />
                </div>
                <Select
                  aria-label={`${msg("school.day")} ${i + 1}`}
                  value={u.day}
                  onChange={(e) => changeLine(u.id, { day: e.target.value })}
                >
                  {upTo(days).map((d) => (
                    <option key={d} value={d}>
                      {dayName(d)}
                    </option>
                  ))}
                </Select>
                <Select
                  aria-label={`${msg("school.lesson")} ${i + 1}`}
                  value={u.period}
                  onChange={(e) => changeLine(u.id, { period: e.target.value })}
                >
                  <option value="">{msg("school.timetable.wholeDay")}</option>
                  {upTo(periods).map((p) => (
                    <option key={p} value={p}>
                      {msg("school.period", { number: p })}
                    </option>
                  ))}
                </Select>
                <RemoveLine
                  line={i + 1}
                  disabled={false}
                  onClick={() => setUnavailable((all) => all.filter((x) => x.id !== u.id))}
                />
              </div>
            ))}
            <AddLine
              onClick={() =>
                setUnavailable((all) => [
                  ...all,
                  { id: (all.at(-1)?.id ?? 0) + 1, staffNo: "", day: "1", period: "" },
                ])
              }
            />
          </div>
        </Section>

        <Checkbox
          label={msg("school.timetable.arrangeNow")}
          checked={arrange}
          onCheckedChange={(on) => setArrange(on === true)}
        />
        <ProblemMessage problem={problem} />
        <CardFooter className="px-0 sm:px-0">
          <Button type="submit" loading={busy} disabled={full || !term}>
            {msg("school.timetable.make")}
          </Button>
        </CardFooter>
      </form>
    </>
  );
}
