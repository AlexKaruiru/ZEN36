"use client";

import { useQuery } from "@tanstack/react-query";
import { useEffect } from "react";
import { PreviewButton } from "@/components/documents/preview";
import { QueryState } from "@/components/query-state";
import { Card, CardBody, type Column, DataTable, type Fact, Facts, PageHeader } from "@/components/ui";
import { useScreenTab } from "@/components/workspace/workspace";
import { type ResultSlip, schoolApi } from "@/lib/api/school/school";
import type { Doc } from "@/lib/documents/document";
import { tableOf } from "@/lib/documents/from-columns";
import { formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** One student's results, to look at, print or download. */
export default function ResultSlipScreen() {
  const { source = "", no = "" } = useScreenTab().params;
  const slip = useQuery({
    queryKey: ["school", "slip", source, no],
    queryFn: () => schoolApi.slip(source, no),
  });
  return <QueryState query={slip}>{(s) => <SlipPage slip={s} />}</QueryState>;
}

type Line = ResultSlip["subjects"][number];

const columns: Column<Line>[] = [
  { accessorKey: "subjectName", header: msg("school.subject"), meta: { primary: true } },
  {
    accessorKey: "score",
    header: msg("school.score"),
    meta: { numeric: true },
    cell: ({ row }) => formatNumber(row.original.score),
  },
  { accessorKey: "grade", header: msg("school.band.grade") },
  { accessorKey: "points", header: msg("school.band.points"), meta: { numeric: true } },
  { accessorKey: "streamPosition", header: msg("school.positionStream"), meta: { numeric: true } },
  { accessorKey: "gradePosition", header: msg("school.positionGrade"), meta: { numeric: true } },
  { accessorKey: "remark", header: msg("school.band.remark") },
  { accessorKey: "teacher", header: msg("school.teacher") },
];

const of = (position: number, count: number) => msg("school.positionOf", { position, count });

const factsOf = (s: ResultSlip) =>
  [
    { label: msg("school.stream"), value: `${s.gradeName}, ${s.streamName}` },
    { label: msg("school.classTeacher"), value: s.classTeacher },
    { label: msg("school.result.mean"), value: `${formatNumber(s.mean)} (${s.meanGrade})` },
    { label: msg("school.result.total"), value: formatNumber(s.total) },
    { label: msg("school.positionStream"), value: of(s.streamPosition, s.streamCount) },
    { label: msg("school.positionGrade"), value: of(s.gradePosition, s.gradeCount) },
    { label: msg("school.band.remark"), value: s.remark },
  ] satisfies Fact[];

export const slipPaper = (s: ResultSlip): Doc => ({
  title: msg("school.slip"),
  number: s.sourceName,
  fileName: `${msg("school.slip")} ${s.admissionNo} ${s.source}`,
  facts: [
    { label: msg("school.student"), value: s.name },
    { label: msg("school.admissionNo"), value: s.admissionNo },
    ...factsOf(s),
  ],
  tables: [tableOf(columns, s.subjects)],
  sign: [msg("school.classTeacher"), msg("school.guardian")],
});

function SlipPage({ slip }: { slip: ResultSlip }) {
  const { setTitle } = useScreenTab();
  const title = `${slip.name}, ${slip.sourceName}`;
  useEffect(() => setTitle(title), [setTitle, title]);
  return (
    <>
      <PageHeader
        title={slip.name}
        description={`${slip.sourceName}, ${slip.admissionNo}`}
        actions={<PreviewButton of={() => slipPaper(slip)} />}
      />
      <div className="space-y-6">
        <Card>
          <CardBody>
            <Facts items={factsOf(slip)} />
          </CardBody>
        </Card>
        <DataTable
          label={msg("school.subjects")}
          columns={columns}
          rows={slip.subjects}
          rowId={(l) => l.subjectCode}
          searchable={false}
          preview={false}
        />
      </div>
    </>
  );
}
