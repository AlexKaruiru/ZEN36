"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { ChoiceSelect } from "@/components/choice-select";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  Alert,
  Badge,
  Button,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Select,
  Switch,
  Tabs,
} from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { type Boarder, type Dormitory, type Exeat, schoolApi, type Term } from "@/lib/api/school/school";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, StudentSelect, TermSelect, useSchoolChoices, WithTerm } from "./shared";

const useDormitories = () =>
  useQuery({ queryKey: ["school", "dormitories"], queryFn: schoolApi.dormitories });
const useOccupancy = (term: string) =>
  useQuery({ queryKey: ["school", "occupancy", term], queryFn: () => schoolApi.occupancy(term) });
const useBoarders = (term: string) =>
  useQuery({ queryKey: ["school", "boarders", term], queryFn: () => schoolApi.boarders(term) });

export default function BoardingScreen() {
  return (
    <WithTerm>
      {(term, select, terms) => (
        <>
          <PageHeader
            title={msg("menu.edu.boarding")}
            description={msg("school.boarding.intro")}
            actions={select}
          />
          <Tabs
            tabs={[
              {
                id: "boarders",
                label: msg("school.boarders"),
                content: <Boarders key={term.code} term={term} terms={terms} />,
              },
              { id: "dormitories", label: msg("school.dormitories"), content: <Dormitories term={term} /> },
              { id: "exeats", label: msg("school.exeats"), content: <Exeats term={term} /> },
            ]}
          />
        </>
      )}
    </WithTerm>
  );
}

const genderText = (gender: string | null | undefined) =>
  gender ? msg(gender === "F" ? "school.gender.F" : "school.gender.M") : "";

type RollOver = Awaited<ReturnType<typeof schoolApi.rollOver>>;

function Boarders({ term, terms }: { term: Term; terms: Term[] }) {
  const canManage = useCan("edu.boarding.manage");
  const boarders = useBoarders(term.code);
  const [copying, setCopying] = useState(false);
  const [copied, setCopied] = useState<RollOver | null>(null);
  const columns: Column<Boarder>[] = [
    { accessorKey: "name", header: msg("school.student"), meta: { primary: true } },
    { accessorKey: "admissionNo", header: msg("school.admissionNo") },
    { id: "gender", accessorFn: (b) => genderText(b.gender), header: msg("school.gender") },
    { accessorKey: "dormitoryName", header: msg("school.dormitory") },
    { accessorKey: "bedNo", header: msg("school.bed") },
  ];
  return (
    <QueryState query={boarders}>
      {(all) => (
        <>
          {copied && (
            <Alert
              tone={copied.notCopied.length ? "warning" : "success"}
              title={msg("school.rollOver.done", { count: copied.copied })}
              className="mb-4"
            >
              {copied.notCopied.map((why) => (
                <p key={why}>{why}</p>
              ))}
            </Alert>
          )}
          <SetupList
            label={msg("school.boarders")}
            columns={columns}
            rows={all}
            rowId={(b) => b.admissionNo}
            name={(b) => b.name}
            addLabel={msg("school.giveBed")}
            empty={msg("school.boarders.empty")}
            readOnly={!canManage}
            toolbar={
              canManage &&
              terms.length > 1 && (
                <Button variant="secondary" onClick={() => setCopying(true)}>
                  {msg("school.rollOver")}
                </Button>
              )
            }
            form={(b, onClose) => <BedDialog term={term} boarder={b} onClose={onClose} />}
            remove={{
              effect: msg("school.boarder.remove"),
              action: (b) => schoolApi.removeBed(term.code, b.admissionNo),
              refresh,
            }}
          />
          {copying && (
            <RollOverDialog
              term={term}
              terms={terms.filter((t) => t.code !== term.code)}
              onClose={() => setCopying(false)}
              onDone={setCopied}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

function BedDialog({ term, boarder, onClose }: { term: Term; boarder?: Boarder; onClose: () => void }) {
  const { data: dormitories } = useOccupancy(term.code);
  const [student, setStudent] = useState(boarder?.admissionNo ?? "");
  const [dormitory, setDormitory] = useState(boarder?.dormitoryCode ?? "");
  const [bed, setBed] = useState(boarder?.bedNo ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={boarder ? msg("party.edit", { name: boarder.name }) : msg("school.giveBed")}
      description={msg("school.giveBed.body", { term: term.name })}
      submitLabel={msg("common.save")}
      action={() =>
        schoolApi.giveBed({
          admissionNo: student,
          termCode: term.code,
          dormitoryCode: dormitory,
          bedNo: orNull(bed),
        })
      }
      refresh={refresh}
    >
      {!boarder && (
        <Field label={msg("school.student")} required>
          <StudentSelect year={term.year} value={student} onChange={setStudent} />
        </Field>
      )}
      <div className="grid grid-cols-[2fr_1fr] gap-4">
        <Field label={msg("school.dormitory")} required>
          <Select value={dormitory} onChange={(e) => setDormitory(e.target.value)}>
            <option value="">{msg("school.pickDormitory")}</option>
            {dormitories?.map((d) => (
              <option
                key={d.dormitoryCode}
                value={d.dormitoryCode}
                disabled={d.free <= 0 && d.dormitoryCode !== boarder?.dormitoryCode}
              >
                {msg("school.dormitory.free", { name: d.dormitoryName, free: Math.max(0, d.free) })}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("school.bed")}>
          <Input value={bed} maxLength={10} onChange={(e) => setBed(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}

function RollOverDialog({
  term,
  terms,
  onClose,
  onDone,
}: {
  term: Term;
  terms: Term[];
  onClose: () => void;
  onDone: (result: RollOver) => void;
}) {
  const [from, setFrom] = useState(
    terms.filter((t) => t.startDate < term.startDate).at(-1)?.code ?? terms.at(-1)?.code ?? "",
  );
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.rollOver.title", { term: term.name })}
      description={msg("school.rollOver.body")}
      submitLabel={msg("school.rollOver")}
      action={() => schoolApi.rollOver(from, term.code)}
      refresh={refresh}
      onDone={onDone}
    >
      <Field label={msg("school.fees.copyFrom")} required>
        <TermSelect terms={terms} value={from} onChange={setFrom} />
      </Field>
    </ActionDialog>
  );
}

function Dormitories({ term }: { term: Term }) {
  const canManage = useCan("edu.boarding.manage");
  const dormitories = useDormitories();
  const { data: occupancy } = useOccupancy(term.code);
  const { data: choices } = useSchoolChoices();
  const taken = (d: Dormitory) => occupancy?.find((o) => o.dormitoryCode === d.code)?.occupied ?? 0;
  const columns: Column<Dormitory>[] = [
    { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.code") },
    {
      id: "gender",
      accessorFn: (d) => genderText(d.gender) || msg("school.gender.both"),
      header: msg("school.dormitory.for"),
    },
    ...(choices?.campuses.length
      ? [
          {
            id: "campus",
            accessorFn: (d: Dormitory) => choices.campuses.find((c) => c.code === d.campus)?.name ?? d.campus,
            header: msg("school.campus"),
          },
        ]
      : []),
    { accessorKey: "capacity", header: msg("school.beds"), meta: { numeric: true } },
    { id: "taken", accessorFn: taken, header: msg("school.beds.taken"), meta: { numeric: true } },
    {
      id: "active",
      accessorFn: (d) => msg(d.isActive ? "common.active" : "common.inactive"),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
    },
  ];
  return (
    <QueryState query={dormitories}>
      {(all) => (
        <SetupList
          label={msg("school.dormitories")}
          columns={columns}
          rows={all}
          rowId={(d) => d.code}
          name={(d) => d.name}
          empty={msg("school.dormitories.empty")}
          readOnly={!canManage}
          form={(d, onClose) => <DormitoryDialog dormitory={d} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function DormitoryDialog({ dormitory, onClose }: { dormitory?: Dormitory; onClose: () => void }) {
  const { data: choices } = useSchoolChoices();
  const [form, setForm] = useState({ code: "", name: "", gender: "", campus: "" });
  const [capacity, setCapacity] = useState(String(dormitory?.capacity ?? ""));
  const [isActive, setActive] = useState(dormitory?.isActive ?? true);
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={dormitory ? msg("party.edit", { name: dormitory.name }) : msg("school.dormitory.new")}
      submitLabel={msg("common.save")}
      action={() =>
        dormitory
          ? schoolApi.changeDormitory(dormitory.code, { capacity: Number(capacity), isActive })
          : schoolApi.addDormitory({
              code: form.code,
              name: form.name,
              gender: orNull(form.gender),
              campus: orNull(form.campus),
              capacity: Number(capacity),
            })
      }
      refresh={refresh}
    >
      {!dormitory && (
        <>
          <Field label={msg("ledger.col.name")} required>
            <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
          </Field>
          <div className="grid grid-cols-2 gap-4">
            <Field label={msg("ledger.col.code")} required>
              <Input value={form.code} maxLength={20} onChange={(e) => set({ code: e.target.value })} />
            </Field>
            <Field label={msg("school.dormitory.for")}>
              <Select value={form.gender} onChange={(e) => set({ gender: e.target.value })}>
                <option value="">{msg("school.gender.both")}</option>
                <option value="F">{msg("school.gender.F")}</option>
                <option value="M">{msg("school.gender.M")}</option>
              </Select>
            </Field>
          </div>
          {choices?.campuses.length ? (
            <Field label={msg("school.campus")}>
              <ChoiceSelect
                options={choices.campuses}
                placeholder={msg("school.pickCampus")}
                value={form.campus}
                onChange={(campus) => set({ campus })}
              />
            </Field>
          ) : null}
        </>
      )}
      <Field label={msg("school.beds")} required>
        <Input
          type="number"
          min={1}
          max={2000}
          value={capacity}
          onChange={(e) => setCapacity(e.target.value)}
        />
      </Field>
      {dormitory && <Switch label={msg("school.inUse")} checked={isActive} onCheckedChange={setActive} />}
    </ActionDialog>
  );
}

function Exeats({ term }: { term: Term }) {
  const canManage = useCan("edu.boarding.manage");
  const out = useQuery({ queryKey: ["school", "exeats"], queryFn: schoolApi.outNow });
  const [sending, setSending] = useState(false);
  const [back, setBack] = useState<Exeat | null>(null);
  const columns: Column<Exeat>[] = [
    { accessorKey: "name", header: msg("school.student"), meta: { primary: true } },
    { accessorKey: "reason", header: msg("school.exeat.reason") },
    { accessorKey: "collectedBy", header: msg("school.exeat.with") },
    {
      accessorKey: "leftAt",
      header: msg("school.exeat.left"),
      cell: ({ row }) => formatDateTime(row.original.leftAt),
    },
    {
      accessorKey: "expectedBack",
      header: msg("school.exeat.expected"),
      cell: ({ row }) => (
        <span className="flex flex-wrap items-center gap-2">
          {formatDateTime(row.original.expectedBack)}
          {row.original.overdue && <Badge tone="danger">{msg("school.exeat.late")}</Badge>}
        </span>
      ),
    },
    ...(canManage
      ? [
          {
            id: "back",
            header: msg("common.action"),
            enableSorting: false,
            cell: ({ row }) => (
              <Button variant="ghost" size="sm" onClick={() => setBack(row.original)}>
                {msg("school.exeat.back")}
              </Button>
            ),
          } satisfies Column<Exeat>,
        ]
      : []),
  ];
  return (
    <QueryState query={out}>
      {(all) => (
        <>
          <DataTable
            label={msg("school.exeats")}
            columns={columns}
            rows={all}
            rowId={(e) => e.id}
            searchable={all.length > 10}
            toolbar={
              canManage && (
                <Button onClick={() => setSending(true)}>
                  <Plus aria-hidden />
                  {msg("school.exeat.new")}
                </Button>
              )
            }
            empty={<EmptyState title={msg("school.exeats.empty")} />}
          />
          {sending && <ExeatDialog term={term} onClose={() => setSending(false)} />}
          {back && (
            <ActionDialog
              open
              onClose={() => setBack(null)}
              title={msg("school.exeat.backTitle", { name: back.name })}
              submitLabel={msg("school.exeat.back")}
              action={() => schoolApi.back(back.id)}
              refresh={refresh}
            />
          )}
        </>
      )}
    </QueryState>
  );
}

function ExeatDialog({ term, onClose }: { term: Term; onClose: () => void }) {
  const { data: boarders } = useBoarders(term.code);
  const [student, setStudent] = useState("");
  const [back, setBack] = useState("");
  const [reason, setReason] = useState("");
  const [collectedBy, setCollectedBy] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.exeat.new")}
      description={msg("school.exeat.body")}
      submitLabel={msg("common.save")}
      action={() =>
        schoolApi.sendOut({
          admissionNo: student,
          expectedBack: new Date(back).toISOString(),
          reason,
          collectedBy: orNull(collectedBy),
        })
      }
      refresh={refresh}
    >
      <Field label={msg("school.student")} required>
        <ChoiceSelect
          options={boarders?.map((b) => ({ code: b.admissionNo, name: b.name }))}
          placeholder={msg("school.pickStudent")}
          value={student}
          onChange={setStudent}
        />
      </Field>
      <Field label={msg("school.exeat.expected")} required>
        <Input type="datetime-local" value={back} onChange={(e) => setBack(e.target.value)} />
      </Field>
      <Field label={msg("school.exeat.reason")} required>
        <Input value={reason} maxLength={200} onChange={(e) => setReason(e.target.value)} />
      </Field>
      <Field label={msg("school.exeat.with")}>
        <Input value={collectedBy} maxLength={150} onChange={(e) => setCollectedBy(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
