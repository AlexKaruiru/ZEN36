"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import {
  Alert,
  type Column,
  DataTable,
  EmptyState,
  Field,
  PageHeader,
  Select,
  YearSelect,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type Grade, type ResultRow, schoolApi } from "@/lib/api/school/school";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useCombinations, useExams } from "./exams";
import { GradeSelect, paths, StreamSelect, streamName, thisYear, useGrades } from "./shared";

const columnsOf = (grades: Grade[] | undefined, inStream: boolean): Column<ResultRow>[] => [
  {
    id: "position",
    accessorFn: (r) => (inStream ? r.streamPosition : r.gradePosition),
    header: msg("school.position"),
    meta: { numeric: true },
  },
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "admissionNo", header: msg("school.admissionNo") },
  { id: "stream", accessorFn: (r) => streamName(grades, r.streamCode), header: msg("school.stream") },
  { accessorKey: "subjects", header: msg("school.subjects"), meta: { numeric: true } },
  ...(["total", "mean"] as const).map(
    (key): Column<ResultRow> => ({
      accessorKey: key,
      header: msg(`school.result.${key}`),
      meta: { numeric: true },
      cell: ({ row }) => formatNumber(row.original[key]),
    }),
  ),
  { accessorKey: "meanGrade", header: msg("school.band.grade") },
  {
    accessorKey: "meanPoints",
    header: msg("school.band.points"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.meanPoints),
  },
];

/** A grade in the order of its results: of one exam, or of several combined. */
export default function ResultsScreen() {
  // Opened from an exam: that one is chosen already.
  const given = useScreenTab().params.source ?? "";
  const canManage = useCan("edu.exams.manage");
  const [year, setYear] = useState(thisYear());
  const [chosen, setSource] = useState(given);
  const [chosenGrade, setGrade] = useState("");
  const [stream, setStream] = useState("");
  const exams = useExams(year);
  const { data: combinations } = useCombinations(year);
  const { data: grades } = useGrades();
  const shown = exams.data?.filter((e) => e.published || canManage) ?? [];
  const known = [...shown, ...(combinations ?? [])];
  const source = known.some((s) => s.code === chosen) || chosen === given ? chosen : "";
  const open = grades?.filter((g) => g.isActive) ?? [];
  const grade = chosenGrade || (open.length === 1 && open[0]?.code) || "";
  const draft = shown.some((e) => e.code === source && !e.published);
  return (
    <>
      <PageHeader title={msg("menu.edu.results")} description={msg("school.results.intro")} />
      <div className="mb-6 grid max-w-4xl gap-4 sm:grid-cols-4">
        <Field label={msg("month.year")}>
          <YearSelect value={year} onChange={setYear} />
        </Field>
        <Field label={msg("school.results.of")}>
          <Select value={source} onChange={(e) => setSource(e.target.value)}>
            <option value="">{msg("school.pickExam")}</option>
            {source && !known.some((s) => s.code === source) && <option value={source}>{source}</option>}
            <optgroup label={msg("menu.edu.exams")}>
              {shown.map((e) => (
                <option key={e.code} value={e.code}>
                  {e.name}
                </option>
              ))}
            </optgroup>
            {combinations?.length ? (
              <optgroup label={msg("school.combinations")}>
                {combinations.map((c) => (
                  <option key={c.code} value={c.code}>
                    {c.name}
                  </option>
                ))}
              </optgroup>
            ) : null}
          </Select>
        </Field>
        <Field label={msg("school.grade")}>
          <GradeSelect
            grades={grades}
            value={grade}
            onChange={(code) => {
              setGrade(code);
              setStream("");
            }}
            none={msg("school.pickGrade")}
          />
        </Field>
        <Field label={msg("school.stream")}>
          <StreamSelect
            grades={grades?.filter((g) => g.code === grade)}
            value={stream}
            onChange={setStream}
            none={msg("school.allStreams")}
          />
        </Field>
      </div>
      {draft && (
        <Alert tone="warning" className="mb-6">
          {msg("school.results.draft")}
        </Alert>
      )}
      {source && grade ? (
        <MeritList source={source} grade={grade} stream={stream} grades={grades} />
      ) : (
        <EmptyState title={msg("school.results.pick")} />
      )}
    </>
  );
}

function MeritList({
  source,
  grade,
  stream,
  grades,
}: {
  source: string;
  grade: string;
  stream: string;
  grades: Grade[] | undefined;
}) {
  const { open } = useWorkspace();
  const results = useQuery({
    queryKey: ["school", "results", source, grade],
    queryFn: () => schoolApi.results(source, grade),
  });
  return (
    <QueryState query={results}>
      {(all) => (
        <DataTable
          label={msg("school.meritList")}
          columns={columnsOf(grades, Boolean(stream))}
          rows={stream ? all.filter((r) => r.streamCode === stream) : all}
          rowId={(r) => r.admissionNo}
          onRowClick={(r) =>
            open(`${paths.results}/${encodeURIComponent(source)}/${encodeURIComponent(r.admissionNo)}`)
          }
          empty={<EmptyState title={msg("school.results.empty")} />}
        />
      )}
    </QueryState>
  );
}
