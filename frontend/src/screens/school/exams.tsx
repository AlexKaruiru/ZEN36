"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  AmountInput,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Tabs,
  YearSelect,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Combination, type Exam, schoolApi } from "@/lib/api/school/school";
import { formatDate, formatNumber, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import {
  currentTerm,
  PublishedBadge,
  paths,
  refresh,
  TermSelect,
  thisYear,
  useScales,
  useTerms,
} from "./shared";

export const useExams = (year: number) =>
  useQuery({ queryKey: ["school", "exams", year], queryFn: () => schoolApi.exams(year) });
export const useCombinations = (year: number) =>
  useQuery({ queryKey: ["school", "combinations", year], queryFn: () => schoolApi.combinations(year) });

export default function ExamsScreen() {
  const [year, setYear] = useState(thisYear());
  return (
    <>
      <PageHeader
        title={msg("menu.edu.exams")}
        description={msg("school.exams.intro")}
        actions={<YearSelect value={year} onChange={setYear} />}
      />
      <Tabs
        tabs={[
          { id: "exams", label: msg("menu.edu.exams"), content: <Exams year={year} /> },
          {
            id: "combinations",
            label: msg("school.combinations"),
            content: <Combinations key={year} year={year} />,
          },
        ]}
      />
    </>
  );
}

const useTermName = () => {
  const { data } = useTerms();
  return (code: string) => data?.find((t) => t.code === code)?.name ?? code;
};

function Exams({ year }: { year: number }) {
  const { open } = useWorkspace();
  const canManage = useCan("edu.exams.manage");
  const termName = useTermName();
  const exams = useExams(year);
  const [adding, setAdding] = useState(false);
  const columns: Column<Exam>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    { id: "term", accessorFn: (e) => termName(e.termCode), header: msg("school.term") },
    {
      accessorKey: "satOn",
      header: msg("school.satOn"),
      cell: ({ row }) => formatDate(row.original.satOn),
    },
    { accessorKey: "outOf", header: msg("school.outOf"), meta: { numeric: true } },
    {
      id: "published",
      accessorFn: (e) => msg(e.published ? "school.published" : "school.notPublished"),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <PublishedBadge published={row.original.published} />,
    },
  ];
  const toExam = (e: Exam) => open(`${paths.exams}/${encodeURIComponent(e.code)}`);
  return (
    <QueryState query={exams}>
      {(all) => (
        <>
          <DataTable
            label={msg("menu.edu.exams")}
            columns={columns}
            rows={all}
            rowId={(e) => e.code}
            onRowClick={toExam}
            toolbar={
              canManage && (
                <Button onClick={() => setAdding(true)}>
                  <Plus aria-hidden />
                  {msg("school.exam.new")}
                </Button>
              )
            }
            empty={<EmptyState title={msg("school.exams.empty")} />}
          />
          {adding && <ExamDialog onClose={() => setAdding(false)} onDone={toExam} />}
        </>
      )}
    </QueryState>
  );
}

/** A new exam, or another name, day or scale for one that is not published. */
export function ExamDialog({
  exam,
  onClose,
  onDone,
}: {
  exam?: Exam;
  onClose: () => void;
  onDone?: (exam: Exam) => void;
}) {
  const { data: terms } = useTerms();
  const { data: scales } = useScales();
  const [code, setCode] = useState("");
  const [name, setName] = useState(exam?.name ?? "");
  const [chosenTerm, setTerm] = useState(exam?.termCode ?? "");
  const [satOn, setSatOn] = useState(exam?.satOn ?? today());
  const [outOf, setOutOf] = useState("100");
  const [chosenScale, setScale] = useState(exam?.scaleCode ?? "");
  const term = chosenTerm || (terms && currentTerm(terms)?.code) || "";
  const scale = chosenScale || scales?.[0]?.code || "";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={exam ? msg("party.edit", { name: exam.name }) : msg("school.exam.new")}
      submitLabel={msg("common.save")}
      action={() =>
        exam
          ? schoolApi.changeExam(exam.code, { name, satOn, scaleCode: scale })
          : schoolApi.addExam({ code, name, termCode: term, satOn, outOf: Number(outOf), scaleCode: scale })
      }
      refresh={refresh}
      onDone={onDone}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      {!exam && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("ledger.col.code")} required hint={msg("school.codeHint")}>
            <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value)} />
          </Field>
          <Field label={msg("school.outOf")} required>
            <Input
              type="number"
              min={1}
              max={1000}
              value={outOf}
              onChange={(e) => setOutOf(e.target.value)}
            />
          </Field>
          <Field label={msg("school.term")} required>
            <TermSelect terms={terms} value={term} onChange={setTerm} />
          </Field>
        </div>
      )}
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.satOn")} required>
          <Input type="date" value={satOn} onChange={(e) => setSatOn(e.target.value)} />
        </Field>
        <ScaleField value={scale} onChange={setScale} />
      </div>
    </ActionDialog>
  );
}

function ScaleField({ value, onChange }: { value: string; onChange: (code: string) => void }) {
  const { data: scales } = useScales();
  return (
    <Field
      label={msg("school.scale")}
      required
      hint={scales?.length === 0 ? msg("school.scales.first") : undefined}
    >
      <Select value={value} onChange={(e) => onChange(e.target.value)}>
        {scales?.length === 0 && <option value="" />}
        {scales?.map((s) => (
          <option key={s.code} value={s.code}>
            {s.name}
          </option>
        ))}
      </Select>
    </Field>
  );
}

function Combinations({ year }: { year: number }) {
  const canManage = useCan("edu.exams.manage");
  const combinations = useCombinations(year);
  const { data: exams } = useExams(year);
  const examName = (code: string) => exams?.find((e) => e.code === code)?.name ?? code;
  const columns: Column<Combination>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      id: "parts",
      accessorFn: (c) => c.parts.map((p) => `${examName(p.examCode)} ${formatNumber(p.weight)} %`).join(", "),
      header: msg("school.combination.parts"),
    },
  ];
  return (
    <QueryState query={combinations}>
      {(all) => (
        <SetupList
          label={msg("school.combinations")}
          columns={columns}
          rows={all}
          rowId={(c) => c.code}
          name={(c) => c.name}
          empty={msg("school.combinations.empty")}
          readOnly={!canManage}
          add={(onClose) => <CombinationDialog year={year} exams={exams ?? []} onClose={onClose} />}
          remove={{
            effect: msg("school.combination.remove"),
            action: (c) => schoolApi.removeCombination(c.code),
            refresh,
          }}
        />
      )}
    </QueryState>
  );
}

function CombinationDialog({ year, exams, onClose }: { year: number; exams: Exam[]; onClose: () => void }) {
  const { data: terms } = useTerms();
  const { data: scales } = useScales();
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [term, setTerm] = useState("");
  const [chosenScale, setScale] = useState("");
  const [parts, setParts] = useState([
    { id: 0, examCode: "", weight: "" },
    { id: 1, examCode: "", weight: "" },
  ]);
  const scale = chosenScale || scales?.[0]?.code || "";
  const total = parts.reduce((sum, p) => sum + (Number(p.weight) || 0), 0);
  const change = (id: number, part: Partial<(typeof parts)[number]>) =>
    setParts((all) => all.map((p) => (p.id === id ? { ...p, ...part } : p)));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.combination.new")}
      description={msg("school.combination.body")}
      submitLabel={msg("common.save")}
      disabled={total !== 100}
      action={() =>
        schoolApi.addCombination({
          code,
          name,
          year,
          termCode: term || null,
          scaleCode: scale,
          parts: parts.map((p) => ({ examCode: p.examCode, weight: Number(p.weight) })),
        })
      }
      refresh={refresh}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-3">
        <Field label={msg("ledger.col.code")} required>
          <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value)} />
        </Field>
        <Field label={msg("school.term")}>
          <TermSelect
            terms={terms?.filter((t) => t.year === year)}
            value={term}
            onChange={setTerm}
            none={msg("school.wholeYear")}
          />
        </Field>
        <ScaleField value={scale} onChange={setScale} />
      </div>
      <fieldset className="space-y-2">
        <legend className="mb-1 font-medium text-sm">{msg("school.combination.parts")}</legend>
        {parts.map((p, i) => (
          <div key={p.id} className="grid grid-cols-[2fr_1fr_auto] gap-2">
            <Select
              aria-label={`${msg("school.exam")} ${i + 1}`}
              required
              value={p.examCode}
              onChange={(e) => change(p.id, { examCode: e.target.value })}
            >
              <option value="">{msg("school.pickExam")}</option>
              {exams.map((e) => (
                <option key={e.code} value={e.code}>
                  {e.name}
                </option>
              ))}
            </Select>
            <AmountInput
              aria-label={`${msg("school.weight")} ${i + 1}`}
              placeholder="%"
              required
              value={p.weight}
              onChange={(e) => change(p.id, { weight: e.target.value })}
            />
            <RemoveLine
              line={i + 1}
              disabled={parts.length === 1}
              onClick={() => setParts((all) => all.filter((x) => x.id !== p.id))}
            />
          </div>
        ))}
        <div className="flex items-center justify-between">
          <AddLine
            onClick={() =>
              setParts((all) => [...all, { id: (all.at(-1)?.id ?? 0) + 1, examCode: "", weight: "" }])
            }
          />
          <p className={total === 100 ? "text-success text-sm" : "text-muted text-sm"} role="status">
            {msg("school.combination.total", { total: formatNumber(total) })}
          </p>
        </div>
      </fieldset>
    </ActionDialog>
  );
}
