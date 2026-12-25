"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { QueryState } from "@/components/query-state";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
} from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Away, type RosterSummary, schoolApi } from "@/lib/api/school/school";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AwayFields, PoolFields, readyAway } from "./duty-people";
import { currentTerm, paths, refresh, TermSelect, useTeachers, useTerms } from "./shared";

const columns: Column<RosterSummary>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  {
    accessorKey: "startDate",
    header: msg("common.from"),
    cell: ({ row }) => formatDate(row.original.startDate),
  },
  { accessorKey: "endDate", header: msg("common.to"), cell: ({ row }) => formatDate(row.original.endDate) },
  {
    id: "length",
    accessorFn: (r) => msg(`school.duty.${r.slotLength}`),
    header: msg("school.duty.length"),
  },
  { accessorKey: "teachersPerSlot", header: msg("school.duty.each"), meta: { numeric: true } },
];

export default function DutyScreen() {
  const { open } = useWorkspace();
  const canManage = useCan("edu.duty.manage");
  const rosters = useQuery({ queryKey: ["school", "rosters"], queryFn: schoolApi.rosters });
  const [adding, setAdding] = useState(false);
  const toRoster = (r: { code: string }) => open(`${paths.duty}/${encodeURIComponent(r.code)}`);
  return (
    <>
      <PageHeader
        title={msg("menu.edu.duty")}
        description={msg("school.duty.intro")}
        actions={
          canManage && (
            <Button onClick={() => setAdding(true)}>
              <Plus aria-hidden />
              {msg("school.duty.new")}
            </Button>
          )
        }
      />
      <div className="space-y-8">
        <OnDuty />
        <Section title={msg("school.duty.rosters")}>
          <QueryState query={rosters}>
            {(all) => (
              <DataTable
                label={msg("school.duty.rosters")}
                columns={columns}
                rows={all}
                rowId={(r) => r.code}
                onRowClick={toRoster}
                searchable={all.length > 10}
                empty={<EmptyState title={msg("school.duty.empty")} />}
              />
            )}
          </QueryState>
        </Section>
      </div>
      {adding && <RosterDialog onClose={() => setAdding(false)} onDone={toRoster} />}
    </>
  );
}

function OnDuty() {
  const [date, setDate] = useState(today());
  const onDuty = useQuery({
    queryKey: ["school", "on-duty", date],
    queryFn: () => schoolApi.onDuty(date),
    enabled: Boolean(date),
  });
  return (
    <Section
      title={msg("school.duty.on")}
      actions={
        <Input
          type="date"
          aria-label={msg("school.day")}
          className="w-auto"
          value={date}
          onChange={(e) => setDate(e.target.value)}
        />
      }
    >
      <Card>
        <CardBody>
          <QueryState query={onDuty}>
            {(all) =>
              all.length ? (
                <ul className="space-y-1">
                  {all.map((d) => (
                    <li key={`${d.rosterCode} ${d.staffNo}`} className="flex flex-wrap gap-x-3">
                      <span className="font-medium">{d.teacherName}</span>
                      <span className="text-muted">
                        {`${d.rosterName}, ${formatDate(d.from)}${d.to === d.from ? "" : ` – ${formatDate(d.to)}`}`}
                      </span>
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-muted">{msg("school.duty.nobody")}</p>
              )
            }
          </QueryState>
        </CardBody>
      </Card>
    </Section>
  );
}

function RosterDialog({
  onClose,
  onDone,
}: {
  onClose: () => void;
  onDone: (roster: { code: string }) => void;
}) {
  const { data: terms } = useTerms();
  const [form, setForm] = useState({ code: "", name: "", term: "", from: "", to: "", each: "2" });
  const [slotLength, setLength] = useState<"Day" | "Week">("Week");
  const term = terms?.find((t) => t.code === form.term) ?? (terms && currentTerm(terms));
  const teachers = useTeachers(term?.year ?? 0);
  const [out, setOut] = useState<string[]>([]);
  const [away, setAway] = useState<Away[]>([]);
  const set = (part: Partial<typeof form>) => setForm({ ...form, ...part });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("school.duty.new")}
      description={msg("school.duty.newBody")}
      submitLabel={msg("school.duty.make")}
      disabled={!term}
      action={() =>
        schoolApi.addRoster({
          code: form.code,
          name: form.name,
          termCode: term?.code ?? "",
          startDate: form.from || null,
          endDate: form.to || null,
          teachersPerSlot: Number(form.each),
          slotLength,
          teachers: out.length ? teachers?.filter((t) => !out.includes(t.staffNo)) : null,
          away: readyAway(away),
        })
      }
      refresh={refresh}
      onDone={onDone}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={100} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("ledger.col.code")} required>
          <Input value={form.code} maxLength={20} onChange={(e) => set({ code: e.target.value })} />
        </Field>
        <Field label={msg("school.term")} required>
          <TermSelect terms={terms} value={term?.code ?? ""} onChange={(code) => set({ term: code })} />
        </Field>
        <Field label={msg("common.from")} hint={msg("school.duty.termStart")}>
          <Input
            type="date"
            min={term?.startDate}
            max={term?.endDate}
            value={form.from}
            onChange={(e) => set({ from: e.target.value })}
          />
        </Field>
        <Field label={msg("common.to")} hint={msg("school.duty.termEnd")}>
          <Input
            type="date"
            min={form.from || term?.startDate}
            max={term?.endDate}
            value={form.to}
            onChange={(e) => set({ to: e.target.value })}
          />
        </Field>
        <Field label={msg("school.duty.length")}>
          <Select value={slotLength} onChange={(e) => setLength(e.target.value as typeof slotLength)}>
            <option value="Week">{msg("school.duty.Week")}</option>
            <option value="Day">{msg("school.duty.Day")}</option>
          </Select>
        </Field>
        <Field label={msg("school.duty.each")} required>
          <Input
            type="number"
            min={1}
            max={20}
            value={form.each}
            onChange={(e) => set({ each: e.target.value })}
          />
        </Field>
      </div>
      <PoolFields teachers={teachers} out={out} onChange={setOut} />
      <AwayFields teachers={teachers} away={away} onChange={setAway} />
    </ActionDialog>
  );
}
