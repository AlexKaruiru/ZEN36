"use client";

import { type ReactNode, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { ChoiceSelect, PersonSelect } from "@/components/choice-select";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  type Column,
  Field,
  Input,
  PageHeader,
  Select,
  SuggestInput,
  Switch,
  Tabs,
  YearSelect,
} from "@/components/ui";
import {
  type Assignment,
  type Grade,
  type Scale,
  type Stream,
  type Subject,
  schoolApi,
  type Term,
} from "@/lib/api/school/school";
import { formatDate, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import {
  refresh,
  StreamSelect,
  streamName,
  thisYear,
  useAssignments,
  useGrades,
  useScales,
  useSchoolChoices,
  useSubjects,
  useTerms,
} from "./shared";

export default function SchoolSetupScreen() {
  return (
    <>
      <PageHeader title={msg("menu.edu.setup")} description={msg("school.setup.intro")} />
      <Tabs
        tabs={[
          { id: "terms", label: msg("school.terms"), content: <Terms /> },
          { id: "grades", label: msg("school.grades"), content: <Grades /> },
          { id: "streams", label: msg("school.streams"), content: <Streams /> },
          { id: "subjects", label: msg("school.subjects"), content: <Subjects /> },
          { id: "teachers", label: msg("school.teachers"), content: <Teachers /> },
          { id: "scales", label: msg("school.scales"), content: <Scales /> },
        ]}
      />
    </>
  );
}

interface FormProps<T> {
  record?: T;
  onClose: () => void;
}

/** The dialog of one set-up record: what it is called says whether it is new. */
function SetupDialog({
  name,
  newTitle,
  action,
  onClose,
  children,
  description,
}: {
  /** Of the record being changed. */
  name?: string;
  newTitle: string;
  description?: string;
  action: () => Promise<unknown>;
  onClose: () => void;
  children: ReactNode;
}) {
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={name ? msg("party.edit", { name }) : newTitle}
      description={description}
      submitLabel={msg("common.save")}
      action={action}
      refresh={refresh}
    >
      {children}
    </ActionDialog>
  );
}

/** A code cannot change once it is saved: other records carry it. */
function CodeField({
  value,
  onChange,
  max,
}: {
  value: string;
  onChange: (code: string) => void;
  max: number;
}) {
  return (
    <Field label={msg("ledger.col.code")} required hint={msg("school.codeHint")}>
      <Input value={value} maxLength={max} onChange={(e) => onChange(e.target.value)} />
    </Field>
  );
}

const activeColumn = {
  id: "active",
  accessorFn: (r: { isActive: boolean }) => msg(r.isActive ? "common.active" : "common.inactive"),
  header: msg("ledger.col.status"),
  cell: ({ row }: { row: { original: { isActive: boolean } } }) => (
    <ActiveBadge isActive={row.original.isActive} />
  ),
};

const termColumns: Column<Term>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  {
    accessorKey: "startDate",
    header: msg("common.from"),
    cell: ({ row }) => formatDate(row.original.startDate),
  },
  { accessorKey: "endDate", header: msg("common.to"), cell: ({ row }) => formatDate(row.original.endDate) },
];

function Terms() {
  const terms = useTerms();
  return (
    <QueryState query={terms}>
      {(all) => (
        <SetupList
          label={msg("school.terms")}
          columns={termColumns}
          rows={[...all].reverse()}
          rowId={(t) => t.code}
          name={(t) => t.name}
          empty={msg("school.terms.empty")}
          form={(record, onClose) => <TermDialog record={record} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function TermDialog({ record, onClose }: FormProps<Term>) {
  const [year, setYear] = useState(String(record?.year ?? thisYear()));
  const [number, setNumber] = useState(String(record?.number ?? 1));
  const [name, setName] = useState(record?.name ?? "");
  const [startDate, setStart] = useState(record?.startDate ?? "");
  const [endDate, setEnd] = useState(record?.endDate ?? "");
  const usual = msg("school.termName", { number, year });
  return (
    <SetupDialog
      name={record?.name}
      newTitle={msg("school.term.new")}
      onClose={onClose}
      action={() => {
        const body = { name: name.trim() || usual, startDate, endDate };
        return record
          ? schoolApi.changeTerm(record.code, body)
          : schoolApi.addTerm({
              code: `${year}-T${number}`,
              year: Number(year),
              number: Number(number),
              ...body,
            });
      }}
    >
      {!record && (
        <div className="grid grid-cols-2 gap-4">
          <Field label={msg("month.year")} required>
            <Input
              type="number"
              min={2000}
              max={2200}
              value={year}
              onChange={(e) => setYear(e.target.value)}
            />
          </Field>
          <Field label={msg("school.termNumber")} required>
            <Select value={number} onChange={(e) => setNumber(e.target.value)}>
              {[1, 2, 3, 4].map((n) => (
                <option key={n}>{n}</option>
              ))}
            </Select>
          </Field>
        </div>
      )}
      <Field label={msg("ledger.col.name")}>
        <Input value={name} placeholder={usual} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("school.firstDay")} required>
          <Input type="date" value={startDate} onChange={(e) => setStart(e.target.value)} />
        </Field>
        <Field label={msg("school.lastDay")} required>
          <Input type="date" min={startDate} value={endDate} onChange={(e) => setEnd(e.target.value)} />
        </Field>
      </div>
    </SetupDialog>
  );
}

const gradeColumns: Column<Grade>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "level", header: msg("school.level"), meta: { numeric: true } },
  {
    id: "streams",
    accessorFn: (g) => g.streams.map((s) => s.name).join(", "),
    header: msg("school.streams"),
  },
  activeColumn,
];

function Grades() {
  const grades = useGrades();
  return (
    <QueryState query={grades}>
      {(all) => (
        <SetupList
          label={msg("school.grades")}
          columns={gradeColumns}
          rows={all}
          rowId={(g) => g.code}
          name={(g) => g.name}
          empty={msg("school.grades.empty")}
          form={(record, onClose) => (
            <GradeDialog record={record} next={(all.at(-1)?.level ?? 0) + 1} onClose={onClose} />
          )}
        />
      )}
    </QueryState>
  );
}

function GradeDialog({ record, next, onClose }: FormProps<Grade> & { next: number }) {
  const [code, setCode] = useState("");
  const [name, setName] = useState(record?.name ?? "");
  const [level, setLevel] = useState(String(record?.level ?? next));
  const [isActive, setActive] = useState(record?.isActive ?? true);
  return (
    <SetupDialog
      name={record?.name}
      newTitle={msg("school.grade.new")}
      onClose={onClose}
      action={() =>
        record
          ? schoolApi.changeGrade(record.code, { name, level: Number(level), isActive })
          : schoolApi.addGrade({ code, name, level: Number(level) })
      }
    >
      {!record && <CodeField value={code} onChange={setCode} max={10} />}
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("school.level")} required hint={msg("school.levelHint")}>
        <Input type="number" min={0} max={30} value={level} onChange={(e) => setLevel(e.target.value)} />
      </Field>
      {record && <Switch label={msg("school.inUse")} checked={isActive} onCheckedChange={setActive} />}
    </SetupDialog>
  );
}

function Streams() {
  const grades = useGrades();
  const { data: choices } = useSchoolChoices();
  const gradeName = (code: string) => grades.data?.find((g) => g.code === code)?.name ?? code;
  const columns: Column<Stream>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { id: "grade", accessorFn: (s) => gradeName(s.gradeCode), header: msg("school.grade") },
    { accessorKey: "code", header: msg("ledger.col.code") },
    ...(choices?.campuses.length
      ? [
          {
            id: "campus",
            accessorFn: (s: Stream) => choices.campuses.find((c) => c.code === s.campus)?.name ?? s.campus,
            header: msg("school.campus"),
          },
        ]
      : []),
    activeColumn,
  ];
  return (
    <QueryState query={grades}>
      {(all) => (
        <SetupList
          label={msg("school.streams")}
          columns={columns}
          rows={all.flatMap((g) => g.streams)}
          rowId={(s) => s.code}
          name={(s) => s.name}
          empty={msg("school.streams.empty")}
          form={(record, onClose) => <StreamDialog record={record} grades={all} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function StreamDialog({ record, grades, onClose }: FormProps<Stream> & { grades: Grade[] }) {
  const { data: choices } = useSchoolChoices();
  const [code, setCode] = useState("");
  const [gradeCode, setGrade] = useState("");
  const [name, setName] = useState(record?.name ?? "");
  const [campus, setCampus] = useState(record?.campus ?? "");
  const [isActive, setActive] = useState(record?.isActive ?? true);
  return (
    <SetupDialog
      name={record?.name}
      newTitle={msg("school.stream.new")}
      onClose={onClose}
      action={() =>
        record
          ? schoolApi.changeStream(record.code, { name, campus: orNull(campus), isActive })
          : schoolApi.addStream({ code, gradeCode, name, campus: orNull(campus) })
      }
    >
      {!record && (
        <>
          <Field label={msg("school.grade")} required>
            <Select value={gradeCode} onChange={(e) => setGrade(e.target.value)}>
              <option value="">{msg("school.pickGrade")}</option>
              {grades.map((g) => (
                <option key={g.code} value={g.code}>
                  {g.name}
                </option>
              ))}
            </Select>
          </Field>
          <CodeField value={code} onChange={setCode} max={20} />
        </>
      )}
      <Field label={msg("ledger.col.name")} required hint={msg("school.streamHint")}>
        <Input value={name} maxLength={50} onChange={(e) => setName(e.target.value)} />
      </Field>
      {(choices?.campuses.length || campus) && (
        <Field label={msg("school.campus")} hint={msg("school.campusHint")}>
          <ChoiceSelect
            options={choices?.campuses}
            placeholder={msg("school.pickCampus")}
            value={campus}
            onChange={setCampus}
          />
        </Field>
      )}
      {record && <Switch label={msg("school.inUse")} checked={isActive} onCheckedChange={setActive} />}
    </SetupDialog>
  );
}

const subjectColumns: Column<Subject>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "department", header: msg("school.department") },
  activeColumn,
];

function Subjects() {
  const subjects = useSubjects();
  return (
    <QueryState query={subjects}>
      {(all) => (
        <SetupList
          label={msg("school.subjects")}
          columns={subjectColumns}
          rows={all}
          rowId={(s) => s.code}
          name={(s) => s.name}
          empty={msg("school.subjects.empty")}
          form={(record, onClose) => (
            <SubjectDialog record={record} departments={all.map((s) => s.department)} onClose={onClose} />
          )}
        />
      )}
    </QueryState>
  );
}

function SubjectDialog({
  record,
  departments,
  onClose,
}: FormProps<Subject> & { departments: Subject["department"][] }) {
  const [code, setCode] = useState("");
  const [name, setName] = useState(record?.name ?? "");
  const [department, setDepartment] = useState(record?.department ?? "");
  const [isActive, setActive] = useState(record?.isActive ?? true);
  return (
    <SetupDialog
      name={record?.name}
      newTitle={msg("school.subject.new")}
      onClose={onClose}
      action={() => {
        const body = { name, department: orNull(department) };
        return record
          ? schoolApi.changeSubject(record.code, { ...body, isActive })
          : schoolApi.addSubject({ code, ...body });
      }}
    >
      {!record && <CodeField value={code} onChange={setCode} max={10} />}
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("school.department")}>
        <SuggestInput
          suggestions={departments}
          value={department}
          maxLength={50}
          onChange={(e) => setDepartment(e.target.value)}
        />
      </Field>
      {record && <Switch label={msg("school.inUse")} checked={isActive} onCheckedChange={setActive} />}
    </SetupDialog>
  );
}

function Teachers() {
  const [year, setYear] = useState(thisYear());
  const assignments = useAssignments(year);
  const { data: grades } = useGrades();
  const { data: subjects } = useSubjects();
  const subjectName = (code: string) => subjects?.find((s) => s.code === code)?.name ?? code;
  const columns: Column<Assignment>[] = [
    {
      id: "stream",
      accessorFn: (a) => streamName(grades, a.streamCode),
      header: msg("school.stream"),
      meta: { primary: true },
    },
    {
      id: "subject",
      accessorFn: (a) => (a.subjectCode ? subjectName(a.subjectCode) : msg("school.classTeacher")),
      header: msg("school.subject"),
    },
    { accessorKey: "teacherName", header: msg("school.teacher") },
    { accessorKey: "staffNo", header: msg("hr.staffNo") },
    { accessorKey: "userName", header: msg("school.signIn") },
  ];
  return (
    <QueryState query={assignments}>
      {(all) => (
        <SetupList
          label={msg("school.teachers")}
          columns={columns}
          rows={all}
          rowId={(a) => `${a.streamCode} ${a.subjectCode ?? ""}`}
          name={(a) =>
            `${streamName(grades, a.streamCode)}, ${a.subjectCode ? subjectName(a.subjectCode) : msg("school.classTeacher")}`
          }
          toolbar={<YearSelect ahead value={year} onChange={setYear} />}
          empty={msg("school.teachers.empty")}
          form={(record, onClose) => (
            <TeacherDialog
              record={record}
              year={year}
              known={all}
              grades={grades}
              subjects={subjects}
              onClose={onClose}
            />
          )}
        />
      )}
    </QueryState>
  );
}

function TeacherDialog({
  record,
  year,
  known,
  grades,
  subjects,
  onClose,
}: FormProps<Assignment> & {
  year: number;
  known: Assignment[];
  grades?: Grade[];
  subjects?: Subject[];
}) {
  const { data: choices } = useSchoolChoices();
  const [stream, setStream] = useState(record?.streamCode ?? "");
  const [subject, setSubject] = useState(record?.subjectCode ?? "");
  const [staffNo, setStaffNo] = useState(record?.staffNo ?? "");
  const [name, setName] = useState(record?.teacherName ?? "");
  const [userName, setUserName] = useState(record?.userName ?? "");
  /** Someone who teaches already: their name and sign-in come along. */
  const enterStaffNo = (no: string) => {
    setStaffNo(no);
    const same = known.find((a) => a.staffNo === no.trim().toUpperCase());
    if (!same) return;
    setName(same.teacherName);
    setUserName(same.userName ?? "");
  };
  return (
    <SetupDialog
      name={record?.teacherName}
      newTitle={msg("school.teacher.new")}
      description={msg("school.teacher.body", { year })}
      onClose={onClose}
      action={() =>
        schoolApi.assign({
          year,
          streamCode: stream,
          subjectCode: orNull(subject),
          staffNo,
          teacherName: name,
          userName: orNull(userName),
        })
      }
    >
      {!record && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("school.stream")} required>
            <StreamSelect
              grades={grades}
              value={stream}
              onChange={setStream}
              none={msg("school.pickStream")}
            />
          </Field>
          <Field label={msg("school.subject")}>
            <Select value={subject} onChange={(e) => setSubject(e.target.value)}>
              <option value="">{msg("school.classTeacher")}</option>
              {subjects
                ?.filter((s) => s.isActive)
                .map((s) => (
                  <option key={s.code} value={s.code}>
                    {s.name}
                  </option>
                ))}
            </Select>
          </Field>
        </div>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("hr.staffNo")} required>
          <SuggestInput
            suggestions={known.map((a) => a.staffNo)}
            value={staffNo}
            maxLength={20}
            onChange={(e) => enterStaffNo(e.target.value)}
          />
        </Field>
        <Field label={msg("ledger.col.name")} required>
          <Input value={name} maxLength={150} onChange={(e) => setName(e.target.value)} />
        </Field>
      </div>
      <Field label={msg("school.signIn")} hint={msg("school.signInHint")}>
        <PersonSelect people={choices?.users} value={userName} onChange={setUserName} />
      </Field>
    </SetupDialog>
  );
}

const bandsText = (s: Scale) => s.bands.map((b) => `${b.grade} ${formatNumber(b.min)}+`).join(", ");

const scaleColumns: Column<Scale>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "bands", accessorFn: bandsText, header: msg("school.bands") },
];

function Scales() {
  const scales = useScales();
  return (
    <QueryState query={scales}>
      {(all) => (
        <SetupList
          label={msg("school.scales")}
          columns={scaleColumns}
          rows={all}
          rowId={(s) => s.code}
          name={(s) => s.name}
          empty={msg("school.scales.empty")}
          add={(onClose) => <ScaleDialog onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

const usualBands = [
  ["80", "A", "12", ""],
  ["65", "B", "9", ""],
  ["50", "C", "6", ""],
  ["35", "D", "3", ""],
  ["0", "E", "1", ""],
].map(([min = "", grade = "", points = "", remark = ""], id) => ({ id, min, grade, points, remark }));

/** Scales are never changed: results given with one must stay as they were. */
function ScaleDialog({ onClose }: { onClose: () => void }) {
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [bands, setBands] = useState(usualBands);
  const change = (id: number, part: Partial<(typeof usualBands)[number]>) =>
    setBands((all) => all.map((b) => (b.id === id ? { ...b, ...part } : b)));
  return (
    <SetupDialog
      newTitle={msg("school.scale.new")}
      description={msg("school.scale.body")}
      onClose={onClose}
      action={() =>
        schoolApi.addScale({
          code,
          name,
          bands: bands.map((b) => ({
            min: Number(b.min),
            grade: b.grade,
            points: Number(b.points),
            remark: orNull(b.remark),
          })),
        })
      }
    >
      <div className="grid gap-4 sm:grid-cols-2">
        <CodeField value={code} onChange={setCode} max={20} />
        <Field label={msg("ledger.col.name")} required>
          <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
        </Field>
      </div>
      <fieldset className="space-y-2">
        <legend className="mb-1 font-medium text-sm">{msg("school.bands")}</legend>
        <div className="grid grid-cols-[1fr_1fr_1fr_2fr_auto] gap-2 text-muted text-xs" aria-hidden>
          <span>{msg("school.band.min")}</span>
          <span>{msg("school.band.grade")}</span>
          <span>{msg("school.band.points")}</span>
          <span>{msg("school.band.remark")}</span>
          <span className="w-9" />
        </div>
        {bands.map((b, i) => (
          <div key={b.id} className="grid grid-cols-[1fr_1fr_1fr_2fr_auto] gap-2">
            {(["min", "grade", "points", "remark"] as const).map((part) => (
              <Input
                key={part}
                aria-label={`${msg(`school.band.${part}`)} ${i + 1}`}
                required={part !== "remark"}
                type={part === "min" || part === "points" ? "number" : "text"}
                step="any"
                min={0}
                max={100}
                maxLength={part === "grade" ? 5 : 100}
                value={b[part]}
                onChange={(e) => change(b.id, { [part]: e.target.value })}
              />
            ))}
            <RemoveLine
              line={i + 1}
              disabled={bands.length === 1}
              onClick={() => setBands((all) => all.filter((x) => x.id !== b.id))}
            />
          </div>
        ))}
        {bands.length < 20 && (
          <AddLine
            onClick={() =>
              setBands((all) => [
                ...all,
                { id: Math.max(...all.map((b) => b.id)) + 1, min: "", grade: "", points: "", remark: "" },
              ])
            }
          />
        )}
      </fieldset>
    </SetupDialog>
  );
}
