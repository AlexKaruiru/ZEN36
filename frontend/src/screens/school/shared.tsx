"use client";

import { type QueryKey, useQuery } from "@tanstack/react-query";
import { type ReactNode, useState } from "react";
import { QueryState } from "@/components/query-state";
import { Badge, Combobox, EmptyState, Select } from "@/components/ui";
import {
  type Exam,
  type Grade,
  type Stream,
  schoolApi,
  type Teacher,
  type Term,
} from "@/lib/api/school/school";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

export const paths = {
  students: "/school/students",
  exams: "/school/exams",
  results: "/school/results",
  duty: "/school/duty",
  timetable: "/school/timetable",
};
/** What is out of date after any change here. */
export const refresh: QueryKey[] = [["school"]];
export const thisYear = () => Number(today().slice(0, 4));

export const useSchoolChoices = () =>
  useQuery({ queryKey: ["school", "choices"], queryFn: schoolApi.choices });
export const useTerms = () => useQuery({ queryKey: ["school", "terms"], queryFn: schoolApi.terms });
export const useGrades = () => useQuery({ queryKey: ["school", "grades"], queryFn: schoolApi.grades });
export const useSubjects = () => useQuery({ queryKey: ["school", "subjects"], queryFn: schoolApi.subjects });
export const useScales = () => useQuery({ queryKey: ["school", "scales"], queryFn: schoolApi.scales });
export const useAssignments = (year: number) =>
  useQuery({ queryKey: ["school", "teachers", year], queryFn: () => schoolApi.teachers(year) });
export const useStudents = (year: number) =>
  useQuery({ queryKey: ["school", "students", year], queryFn: () => schoolApi.students(year) });

/** The term of today; between terms the last one, before the first one the first. Terms come oldest first. */
export const currentTerm = (terms: Term[], now = today()) =>
  terms.find((t) => t.startDate <= now && now <= t.endDate) ??
  terms.filter((t) => t.startDate <= now).at(-1) ??
  terms[0];

export function TermSelect({
  terms,
  value,
  onChange,
  none,
  ...props
}: {
  terms: Term[] | undefined;
  value: string;
  onChange: (code: string) => void;
  /** Adds a choice for no term, with this text. */
  none?: string;
  /** Only without a <Field> around it. */
  "aria-label"?: string;
}) {
  return (
    <Select value={value} onChange={(e) => onChange(e.target.value)} {...props}>
      {none !== undefined && <option value="">{none}</option>}
      {[...(terms ?? [])].reverse().map((t) => (
        <option key={t.code} value={t.code}>
          {t.name}
        </option>
      ))}
    </Select>
  );
}

/** For what is kept per term: starts at today's, with a list to choose another. */
export function WithTerm({
  children,
}: {
  children: (term: Term, select: ReactNode, terms: Term[]) => ReactNode;
}) {
  const terms = useTerms();
  const [code, setCode] = useState("");
  return (
    <QueryState query={terms}>
      {(all) => {
        const term = all.find((t) => t.code === code) ?? currentTerm(all);
        if (!term) return <EmptyState title={msg("school.noTerm")} description={msg("school.noTermBody")} />;
        const select = (
          <TermSelect aria-label={msg("school.term")} terms={all} value={term.code} onChange={setCode} />
        );
        return children(term, select, all);
      }}
    </QueryState>
  );
}

export function GradeSelect({
  grades,
  value,
  onChange,
  none,
  ...props
}: {
  grades: Grade[] | undefined;
  value: string;
  onChange: (code: string) => void;
  none: string;
  "aria-label"?: string;
}) {
  return (
    <Select value={value} onChange={(e) => onChange(e.target.value)} {...props}>
      <option value="">{none}</option>
      {grades
        ?.filter((g) => g.isActive || g.code === value)
        .map((g) => (
          <option key={g.code} value={g.code}>
            {g.name}
          </option>
        ))}
    </Select>
  );
}

/** The streams in use, under their grade. */
export function StreamSelect({
  grades,
  value,
  onChange,
  none,
  ...props
}: {
  grades: Grade[] | undefined;
  value: string;
  onChange: (code: string) => void;
  /** Text while nothing is chosen. */
  none: string;
  "aria-label"?: string;
}) {
  return (
    <Select value={value} onChange={(e) => onChange(e.target.value)} {...props}>
      <option value="">{none}</option>
      {grades?.map((g) => {
        const open = g.streams.filter((s) => (g.isActive && s.isActive) || s.code === value);
        return (
          open.length > 0 && (
            <optgroup key={g.code} label={g.name}>
              {open.map((s) => (
                <option key={s.code} value={s.code}>
                  {streamLabel(g, s)}
                </option>
              ))}
            </optgroup>
          )
        );
      })}
    </Select>
  );
}

/** "Grade 7 East", also when the school calls the stream "7 East". */
const streamLabel = (grade: Grade, stream: Stream) =>
  /\d/.test(stream.name) ? stream.name : `${grade.name} ${stream.name}`;

export function streamName(grades: Grade[] | undefined, code: string): string {
  for (const g of grades ?? []) {
    const stream = g.streams.find((s) => s.code === code);
    if (stream) return streamLabel(g, stream);
  }
  return code;
}

/** A student of a year who has not left. */
export function StudentSelect({
  year,
  value,
  onChange,
}: {
  year: number;
  value: string;
  onChange: (admissionNo: string) => void;
}) {
  const { data } = useStudents(year);
  return (
    <Combobox
      options={(data ?? [])
        .filter((s) => s.status === "Active")
        .map((s) => ({
          value: s.admissionNo,
          label: s.fullName,
          hint: `${s.admissionNo} ${s.streamCode ?? ""}`,
        }))}
      placeholder={msg(data ? "school.pickStudent" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

/** Everyone who teaches in a year, once. */
export function useTeachers(year: number): Teacher[] | undefined {
  const { data } = useAssignments(year);
  if (!data) return undefined;
  const byNo = new Map(data.map((a) => [a.staffNo, { staffNo: a.staffNo, name: a.teacherName }]));
  return [...byNo.values()].sort((a, b) => a.name.localeCompare(b.name));
}

export function TeacherSelect({
  teachers,
  value,
  onChange,
  none = msg("school.pickTeacher"),
  ...props
}: {
  teachers: Teacher[] | undefined;
  value: string;
  onChange: (staffNo: string) => void;
  none?: string;
  "aria-label"?: string;
}) {
  return (
    <Combobox
      options={(teachers ?? []).map((t) => ({ value: t.staffNo, label: t.name, hint: t.staffNo }))}
      placeholder={teachers ? none : msg("common.loading")}
      value={value}
      onChange={onChange}
      {...props}
    />
  );
}

export const PublishedBadge = ({ published }: Pick<Exam, "published">) => (
  <Badge tone={published ? "success" : "warning"}>
    {msg(published ? "school.published" : "school.notPublished")}
  </Badge>
);

/** 1 = Monday, as in the timetable. */
export const dayName = (day: number) =>
  new Intl.DateTimeFormat("en-KE", { weekday: "long", timeZone: "UTC" }).format(
    new Date(Date.UTC(2024, 0, day)),
  );
