"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ActiveBadge } from "@/components/active-status";
import { PersonSelect } from "@/components/choice-select";
import { MoveButtons } from "@/components/move-buttons";
import { ProblemMessage } from "@/components/problem-message";
import { QueryState } from "@/components/query-state";
import { SetupList } from "@/components/setup-list";
import {
  Button,
  Card,
  CardBody,
  Checkbox,
  type Column,
  Field,
  Input,
  PageHeader,
  Section,
  Select,
  Switch,
  Tabs,
  Textarea,
  toast,
} from "@/components/ui";
import { useSubmit } from "@/components/use-submit";
import { WorkingWeekForm } from "@/components/working-week";
import { useScreenTab } from "@/components/workspace/workspace";
import {
  type DeskCategory,
  deskApi,
  type SeverityLevel,
  type StageKind,
  type TicketStage,
} from "@/lib/api/desk/desk";
import { msg } from "@/lib/i18n/msg";
import { refresh, SeverityBadge, useChoices } from "./shared";

export default function DeskSetupScreen() {
  return (
    <>
      <PageHeader title={msg("menu.desk.setup")} description={msg("desk.setup.intro")} />
      <Tabs
        tabs={[
          { id: "categories", label: msg("desk.categories"), content: <Categories /> },
          { id: "stages", label: msg("desk.stages"), content: <Stages /> },
          { id: "severities", label: msg("desk.severities"), content: <Severities /> },
          { id: "hours", label: msg("desk.hours"), content: <Hours /> },
        ]}
      />
    </>
  );
}

const categoryColumns: Column<DeskCategory>[] = [
  { accessorKey: "name", header: msg("desk.category.name"), meta: { primary: true } },
  { accessorKey: "escalateTo", header: msg("desk.escalateTo") },
  {
    id: "active",
    accessorFn: (c) => msg(c.isActive ? "common.active" : "common.inactive"),
    header: msg("ledger.col.status"),
    cell: ({ row }) => <ActiveBadge isActive={row.original.isActive} />,
  },
];

function Categories() {
  const categories = useQuery({ queryKey: ["desk", "categories"], queryFn: deskApi.categories });
  return (
    <QueryState query={categories}>
      {(rows) => (
        <SetupList
          label={msg("desk.categories")}
          columns={categoryColumns}
          rows={rows}
          rowId={(c) => c.id}
          name={(c) => c.name}
          addLabel={msg("desk.category.new")}
          empty={msg("desk.categories.empty")}
          form={(c, onClose) => <CategoryDialog category={c} onClose={onClose} />}
        />
      )}
    </QueryState>
  );
}

function CategoryDialog({ category, onClose }: { category?: DeskCategory; onClose: () => void }) {
  const { data: choices } = useChoices();
  const [name, setName] = useState(category?.name ?? "");
  const [escalateTo, setEscalateTo] = useState(category?.escalateTo ?? "");
  const [isActive, setActive] = useState(category?.isActive ?? true);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={category ? msg("party.edit", { name: category.name }) : msg("desk.category.new")}
      submitLabel={msg("desk.category.save")}
      disabled={!escalateTo.trim()}
      action={() => deskApi.saveCategory(category?.id, { name: name.trim(), escalateTo, isActive })}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("desk.category.name")} required>
        <Input value={name} maxLength={100} onChange={(e) => setName(e.target.value)} />
      </Field>
      <Field label={msg("desk.escalateTo")} required hint={msg("desk.category.personHint")}>
        <PersonSelect people={choices?.people} value={escalateTo} onChange={setEscalateTo} />
      </Field>
      {category && (
        <Switch label={msg("desk.category.active")} checked={isActive} onCheckedChange={setActive} />
      )}
    </ActionDialog>
  );
}

function Stages() {
  const stages = useQuery({ queryKey: ["desk", "stages"], queryFn: deskApi.stages });
  return (
    <QueryState query={stages}>
      {(all) => <StagesForm key={all.map((s) => s.id).join()} stages={all} />}
    </QueryState>
  );
}

const stageKinds: StageKind[] = ["New", "Assigned", "InProgress", "Reopened", "Solved", "Testing", "Closed"];

function StagesForm({ stages }: { stages: TicketStage[] }) {
  const queries = useQueryClient();
  const { setUnsaved } = useScreenTab();
  const { busy, problem, run } = useSubmit();
  // `key` stays with a row while it moves; a new one has no id yet.
  const [rows, setRows] = useState(() => stages.map((s) => ({ ...s, key: s.id, isNew: false })));
  const [name, setName] = useState("");
  const [kind, setKind] = useState<StageKind>("InProgress");
  const update = (next: typeof rows) => {
    setRows(next);
    setUnsaved(true);
  };
  const change = (key: string, patch: Partial<TicketStage>) =>
    update(rows.map((r) => (r.key === key ? { ...r, ...patch } : r)));
  const save = async () => {
    const saved = await deskApi.setStages(
      rows.map((r) => ({
        id: r.isNew ? null : r.id,
        name: r.name.trim(),
        kind: r.kind,
        isActive: r.isActive,
      })),
    );
    setUnsaved(false);
    toast.success(msg("desk.stages.saved"));
    queries.setQueryData(["desk", "stages"], saved);
    await queries.invalidateQueries({ queryKey: ["desk"] });
  };
  return (
    <form onSubmit={run(save)} className="max-w-3xl space-y-6">
      <p className="text-muted text-sm">{msg("desk.stages.intro")}</p>
      <Card>
        <CardBody>
          <ol aria-label={msg("desk.stages")} className="space-y-3">
            {rows.map((r, i) => (
              <li key={r.key} className="flex flex-wrap items-center gap-x-3 gap-y-1">
                <MoveButtons name={r.name} list={rows} index={i} onChange={update} />
                <Input
                  className="min-w-40 flex-1"
                  required
                  maxLength={60}
                  aria-label={msg("desk.stage.nameOf", { name: r.name })}
                  value={r.name}
                  onChange={(e) => change(r.key, { name: e.target.value })}
                />
                <span className="w-32 text-muted text-sm">{msg(`desk.stageKind.${r.kind}`)}</span>
                {r.isNew ? (
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    aria-label={msg("common.removeOne", { name: r.name })}
                    onClick={() => update(rows.filter((x) => x.key !== r.key))}
                  >
                    {msg("common.remove")}
                  </Button>
                ) : (
                  <Checkbox
                    label={msg("desk.stage.active")}
                    aria-label={msg("desk.stage.activeOf", { name: r.name })}
                    checked={r.isActive}
                    onCheckedChange={(on) => change(r.key, { isActive: on === true })}
                  />
                )}
              </li>
            ))}
          </ol>
        </CardBody>
      </Card>
      <Section title={msg("desk.stage.new")}>
        <div className="flex flex-wrap items-end gap-3">
          <Field label={msg("desk.stage.name")} className="flex-1">
            <Input value={name} maxLength={60} onChange={(e) => setName(e.target.value)} />
          </Field>
          <Field label={msg("desk.stage.kind")}>
            <Select value={kind} onChange={(e) => setKind(e.target.value as StageKind)}>
              {stageKinds.map((k) => (
                <option key={k} value={k}>
                  {msg(`desk.stageKind.${k}`)}
                </option>
              ))}
            </Select>
          </Field>
          <Button
            type="button"
            variant="secondary"
            disabled={!name.trim()}
            onClick={() => {
              const key = crypto.randomUUID();
              const added = { id: key, key, name: name.trim(), kind, isActive: true, isNew: true };
              // Next to its like: a second kind of testing belongs beside the first.
              const at = rows.findLastIndex((r) => r.kind === kind) + 1 || rows.length;
              update(rows.toSpliced(at, 0, added));
              setName("");
            }}
          >
            {msg("desk.stage.add")}
          </Button>
        </div>
        <p className="mt-2 text-muted text-sm">{msg(`desk.stageKind.${kind}.hint`)}</p>
      </Section>
      <ProblemMessage problem={problem} />
      <Button type="submit" loading={busy}>
        {msg("desk.stages.save")}
      </Button>
    </form>
  );
}

const severityColumns: Column<SeverityLevel>[] = [
  {
    accessorKey: "severity",
    header: msg("desk.severity"),
    meta: { primary: true },
    cell: ({ row }) => <SeverityBadge severity={row.original.severity} />,
  },
  { accessorKey: "meaning", header: msg("desk.severity.meaning") },
  { accessorKey: "answerHours", header: msg("desk.severity.answer"), meta: { numeric: true } },
  { accessorKey: "resolveHours", header: msg("desk.severity.resolve"), meta: { numeric: true } },
];

function Severities() {
  const choices = useChoices();
  return (
    <QueryState query={choices}>
      {({ severities }) => (
        <SetupList
          label={msg("desk.severities")}
          columns={severityColumns}
          rows={severities}
          rowId={(s) => s.severity}
          name={(s) => msg(`desk.severity.${s.severity}`)}
          empty=""
          form={(s, onClose) => s && <SeverityDialog level={s} onClose={onClose} />}
          canAdd={false}
        />
      )}
    </QueryState>
  );
}

function SeverityDialog({ level, onClose }: { level: SeverityLevel; onClose: () => void }) {
  const [form, setForm] = useState({
    meaning: level.meaning,
    answer: String(level.answerHours),
    resolve: String(level.resolveHours),
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const name = msg(`desk.severity.${level.severity}`);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("desk.severity.edit", { name })}
      submitLabel={msg("common.save")}
      action={() =>
        deskApi.setSeverity(level.severity, {
          meaning: form.meaning.trim(),
          answerHours: Number(form.answer),
          resolveHours: Number(form.resolve),
        })
      }
      refresh={refresh}
      onDone={() => toast.success(msg("party.saved", { name }))}
    >
      <Field label={msg("desk.severity.meaning")} required>
        <Textarea
          rows={2}
          maxLength={300}
          value={form.meaning}
          onChange={(e) => set({ meaning: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("desk.severity.answer")} required hint={msg("desk.severity.answerHint")}>
          <Input
            type="number"
            min={1}
            max={2000}
            value={form.answer}
            onChange={(e) => set({ answer: e.target.value })}
          />
        </Field>
        <Field label={msg("desk.severity.resolve")} required>
          <Input
            type="number"
            min={form.answer || 1}
            max={2000}
            value={form.resolve}
            onChange={(e) => set({ resolve: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}

function Hours() {
  const hours = useQuery({ queryKey: ["desk", "working-hours"], queryFn: deskApi.workingHours });
  const queries = useQueryClient();
  return (
    <QueryState query={hours}>
      {(h) => (
        <WorkingWeekForm
          intro={msg("desk.hours.intro", { zone: h.timeZone })}
          days={h.days}
          offDays={h.closedDays}
          texts={{
            title: msg("desk.closedDays"),
            empty: msg("desk.closedDays.empty"),
            add: msg("desk.closedDay.add"),
          }}
          save={async (days, closedDays) => {
            const saved = await deskApi.setWorkingHours({ days, closedDays });
            queries.setQueryData(["desk", "working-hours"], saved);
          }}
        />
      )}
    </QueryState>
  );
}
