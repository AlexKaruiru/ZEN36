"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Checkbox, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { projectsApi, type TimeEntry } from "@/lib/api/projects/projects";
import type { components } from "@/lib/api/schema";
import { formatDate, formatNumber, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh } from "./shared";

type TimeProject = components["schemas"]["TimeProjectDto"];

/** Adds hours as a draft. `after`: the entry before it, to start from (same project, task and day). */
export function LogTimeDialog({
  projects,
  after,
  onClose,
}: {
  projects: TimeProject[];
  after?: TimeEntry;
  onClose: () => void;
}) {
  const { userName } = useWorkspace();
  const [code, setCode] = useState(
    projects.find((p) => p.code === after?.projectCode)?.code ?? projects[0]?.code ?? "",
  );
  const project = projects.find((p) => p.code === code);
  const [chosenTask, setTask] = useState(after?.taskCode ?? "");
  const task = project?.tasks.find((t) => t.code === chosenTask)?.code ?? project?.tasks[0]?.code ?? "";
  const me = project?.people.find((p) => p.toLowerCase() === userName.toLowerCase());
  const [chosenPerson, setPerson] = useState("");
  const person = project?.people.find((p) => p === chosenPerson) ?? me ?? project?.people[0] ?? "";
  const [date, setDate] = useState(after?.date ?? today());
  const [hours, setHours] = useState("");
  const [description, setDescription] = useState("");
  const [billable, setBillable] = useState(true);
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("prj.time.log")}
      submitLabel={msg("prj.time.save")}
      disabled={!task}
      action={() =>
        projectsApi.logTime({
          projectCode: code,
          taskCode: task,
          date,
          hours: parseAmount(hours),
          description: description.trim(),
          billable: billable && project?.billable === true,
          person: person === me ? null : person,
        })
      }
      refresh={refresh}
      onDone={(t) => toast.success(msg("prj.time.saved", { hours: formatNumber(t.hours) }))}
    >
      <Field label={msg("prj.project.one")} required>
        <Select value={code} onChange={(e) => setCode(e.target.value)}>
          {projects.map((p) => (
            <option key={p.code} value={p.code}>
              {p.name}
            </option>
          ))}
        </Select>
      </Field>
      <Field label={msg("prj.task")} required hint={project?.tasks.length === 0 && msg("prj.noTasks")}>
        <Select value={task} onChange={(e) => setTask(e.target.value)}>
          {project?.tasks.map((t) => (
            <option key={t.code} value={t.code}>
              {t.name}
            </option>
          ))}
        </Select>
      </Field>
      {project && project.people.length > 1 && (
        <Field label={msg("prj.person")} required>
          <Select value={person} onChange={(e) => setPerson(e.target.value)}>
            {project.people.map((p) => (
              <option key={p}>{p}</option>
            ))}
          </Select>
        </Field>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("ledger.journal.date")} required>
          <Input
            type="date"
            min={project?.startDate}
            max={today()}
            value={date}
            onChange={(e) => setDate(e.target.value)}
          />
        </Field>
        <Field label={msg("prj.hours")} required hint={msg("prj.hoursHint")}>
          <AmountInput value={hours} onChange={(e) => setHours(e.target.value)} />
        </Field>
      </div>
      <Field label={msg("prj.whatDone")} required>
        <Textarea value={description} maxLength={500} onChange={(e) => setDescription(e.target.value)} />
      </Field>
      {project?.billable && (
        <Checkbox
          label={msg("prj.billIt")}
          checked={billable}
          onCheckedChange={(on) => setBillable(on === true)}
        />
      )}
    </ActionDialog>
  );
}

const total = (entries: TimeEntry[]) => entries.reduce((sum, t) => sum + t.hours, 0);

/** One after the other: when one is refused the rest wait, and those already done stay done. */
async function each(entries: TimeEntry[], action: (id: string) => Promise<unknown>) {
  for (const t of entries) await action(t.id);
}

const about = (t: TimeEntry) => `${t.person}, ${formatDate(t.date)}, ${t.taskName}: ${t.description}`;

type Doing = "submit" | "approve" | "reject" | "remove";

/** Does one thing to one or more time entries, after asking. */
export function TimeAction({
  doing,
  entries,
  onClose,
}: {
  doing: Doing;
  entries: TimeEntry[];
  onClose: () => void;
}) {
  const [reason, setReason] = useState("");
  const actions = {
    submit: projectsApi.submitTime,
    approve: projectsApi.approveTime,
    reject: (id: string) => projectsApi.rejectTime(id, reason.trim()),
    remove: projectsApi.removeTime,
  };
  const only = entries.length === 1 ? entries[0] : undefined;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg(`prj.time.${doing}Title`, { hours: formatNumber(total(entries)) })}
      description={only ? about(only) : msg("prj.time.many", { count: entries.length })}
      submitLabel={msg(`prj.time.${doing}`)}
      danger={doing === "reject" || doing === "remove"}
      action={() => each(entries, actions[doing])}
      refresh={refresh}
      onDone={() => toast.success(msg(`prj.time.${doing}Done`, { hours: formatNumber(total(entries)) }))}
    >
      {doing === "reject" && (
        <Field label={msg("approval.reason")} required>
          <Textarea value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} />
        </Field>
      )}
    </ActionDialog>
  );
}
