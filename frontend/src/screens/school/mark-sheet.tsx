"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { EntryTable } from "@/components/entry-table";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { Alert, AmountInput, Button, Card, CardFooter, EmptyState, PageHeader, toast } from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { useScreenTab } from "@/components/workspace/workspace";
import { type MarkSheet, schoolApi } from "@/lib/api/school/school";
import { formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { streamName, useGrades, useSubjects } from "./shared";

/** The marks of one subject in one class. */
export default function MarkSheetScreen() {
  const { code = "", stream = "", subject = "" } = useScreenTab().params;
  const sheet = useQuery({
    queryKey: ["school", "marks", code, stream, subject],
    queryFn: () => schoolApi.markSheet(code, stream, subject),
  });
  return <QueryState query={sheet}>{(s) => <SheetPage sheet={s} />}</QueryState>;
}

function SheetPage({ sheet }: { sheet: MarkSheet }) {
  const { setTitle } = useScreenTab();
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const subject = subjects?.find((s) => s.code === sheet.subjectCode)?.name ?? sheet.subjectCode;
  const title = `${subject}, ${streamName(grades, sheet.streamCode)}`;
  useEffect(() => setTitle(title), [setTitle, title]);
  return (
    <>
      <PageHeader
        title={title}
        description={`${sheet.examCode}, ${msg("school.marks.outOf", { max: formatNumber(sheet.outOf) })}`}
      />
      {sheet.students.length ? (
        <SheetForm sheet={sheet} title={title} />
      ) : (
        <EmptyState title={msg("school.stream.noStudents")} />
      )}
    </>
  );
}

function SheetForm({ sheet, title }: { sheet: MarkSheet; title: string }) {
  const { setUnsaved } = useScreenTab();
  const queries = useQueryClient();
  const { busy, problem, run } = useSubmit();
  const [scores, setScores] = useState(() =>
    Object.fromEntries(sheet.students.map((s) => [s.admissionNo, s.score == null ? "" : String(s.score)])),
  );
  const tooHigh = (no: string) => parseAmount(scores[no] ?? "") > sheet.outOf;
  const entered = sheet.students.filter((s) => scores[s.admissionNo]?.trim()).length;
  const save = run(async () => {
    await schoolApi.enterMarks(sheet.examCode, {
      subjectCode: sheet.subjectCode,
      streamCode: sheet.streamCode,
      marks: sheet.students.map(({ admissionNo }) => {
        const typed = scores[admissionNo]?.trim();
        return { admissionNo, score: typed ? parseAmount(typed) : null };
      }),
    });
    setUnsaved(false);
    toast.success(msg("school.marks.saved", { name: title }));
    await queries.invalidateQueries({ queryKey: ["school"] });
  });
  return (
    <form onSubmit={save} className="max-w-2xl space-y-4">
      {sheet.published && <Alert>{msg("school.marks.locked")}</Alert>}
      <Card>
        <EntryTable
          label={msg("school.marks")}
          first={msg("school.student")}
          columns={[msg("school.marks.outOf", { max: formatNumber(sheet.outOf) })]}
          rows={sheet.students.map((s) => ({
            id: s.admissionNo,
            name: s.name,
            hint: s.admissionNo,
            cells: [
              <AmountInput
                key="score"
                aria-label={msg("school.marks.for", { name: s.name })}
                className="max-w-28"
                disabled={sheet.published}
                aria-invalid={tooHigh(s.admissionNo) || undefined}
                value={scores[s.admissionNo]}
                onChange={(e) => setScores((all) => ({ ...all, [s.admissionNo]: e.target.value }))}
              />,
            ],
          }))}
        />
        <CardFooter className="sm:items-center">
          <span className="text-muted text-sm sm:mr-auto">
            {msg("school.marks.of", { entered, all: sheet.students.length })}
          </span>
          {!sheet.published && (
            <Button
              type="submit"
              loading={busy}
              disabled={sheet.students.some((s) => tooHigh(s.admissionNo))}
            >
              {msg("school.marks.save")}
            </Button>
          )}
        </CardFooter>
      </Card>
      {!sheet.published && <p className="text-muted text-sm">{msg("school.marks.hint")}</p>}
      <ProblemMessage problem={problem} />
    </form>
  );
}
