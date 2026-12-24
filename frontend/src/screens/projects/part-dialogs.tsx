"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { AmountInput, Checkbox, Field, Input, Select, toast } from "@/components/ui";
import {
  type CostType,
  type Milestone,
  type Project,
  type ProjectMember,
  type ProjectTask,
  projectsApi,
} from "@/lib/api/projects/projects";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { refresh, useChoices } from "./shared";

/** An amount that may be left empty: then nothing. */
const orNothing = (text: string) => (text.trim() ? parseAmount(text) : 0);
const asText = (value: number | undefined) => (value ? value.toString() : "");
const saved = (name: string) => () => {
  toast.success(msg("party.saved", { name }));
};

/** Leave `task` out to add one. */
export function TaskDialog({
  project,
  task,
  onClose,
}: {
  project: Project;
  task?: ProjectTask;
  onClose: () => void;
}) {
  const [code, setCode] = useState("");
  const [name, setName] = useState(task?.name ?? "");
  const [hours, setHours] = useState(asText(task?.budgetHours));
  const [cost, setCost] = useState(asText(task?.budgetCost));
  const [closed, setClosed] = useState(task?.closed ?? false);
  const budget = () => ({ name: name.trim(), budgetHours: orNothing(hours), budgetCost: orNothing(cost) });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={task ? msg("party.edit", { name: task.name }) : msg("prj.task.new")}
      submitLabel={msg("prj.task.save")}
      action={() =>
        task
          ? projectsApi.updateTask(project.code, task.code, { ...budget(), closed })
          : projectsApi.addTask(project.code, { ...budget(), code: code.trim() })
      }
      refresh={refresh}
      onDone={saved(name.trim())}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      {!task && (
        <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
          <Input value={code} maxLength={20} onChange={(e) => setCode(e.target.value.toUpperCase())} />
        </Field>
      )}
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("prj.budgetHours")}>
          <AmountInput value={hours} onChange={(e) => setHours(e.target.value)} />
        </Field>
        <Field label={msg("prj.budgetCost")}>
          <AmountInput value={cost} onChange={(e) => setCost(e.target.value)} />
        </Field>
      </div>
      {task && (
        <Checkbox
          label={msg("prj.task.close")}
          checked={closed}
          onCheckedChange={(on) => setClosed(on === true)}
        />
      )}
    </ActionDialog>
  );
}

/** Leave `member` out to add someone to the team. */
export function MemberDialog({
  project,
  member,
  onClose,
}: {
  project: Project;
  member?: ProjectMember;
  onClose: () => void;
}) {
  const { data: choices } = useChoices();
  const [userName, setUserName] = useState(member?.userName ?? "");
  const [role, setRole] = useState(member?.role ?? "");
  const [cost, setCost] = useState(asText(member?.costRate));
  const [bill, setBill] = useState(asText(member?.billRate));
  const onTeam = project.members.map((m) => m.userName.toLowerCase());
  const byTheHour = project.billing === "TimeAndMaterials";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={member ? msg("party.edit", { name: member.userName }) : msg("prj.member.new")}
      description={member && msg("prj.member.rateHint")}
      submitLabel={msg("prj.member.save")}
      disabled={!userName.trim()}
      action={() =>
        projectsApi.setMember(project.code, {
          userName: userName.trim(),
          role: role.trim() || null,
          costRate: orNothing(cost),
          billRate: byTheHour ? orNothing(bill) : (member?.billRate ?? 0),
        })
      }
      refresh={refresh}
      onDone={saved(userName.trim())}
    >
      {!member && (
        <Field label={msg("prj.person")} required>
          <PersonSelect
            people={choices?.people.filter((p) => !onTeam.includes(p.code.toLowerCase()))}
            value={userName}
            onChange={setUserName}
          />
        </Field>
      )}
      <Field label={msg("prj.role")}>
        <Input value={role} maxLength={100} onChange={(e) => setRole(e.target.value)} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("prj.costRate")} hint={msg("prj.costRateHint")}>
          <AmountInput value={cost} onChange={(e) => setCost(e.target.value)} />
        </Field>
        {byTheHour && (
          <Field label={msg("prj.billRate")} hint={msg("prj.billRateHint")}>
            <AmountInput value={bill} onChange={(e) => setBill(e.target.value)} />
          </Field>
        )}
      </div>
    </ActionDialog>
  );
}

/** Leave `milestone` out to add one. */
export function MilestoneDialog({
  project,
  milestone,
  onClose,
}: {
  project: Project;
  milestone?: Milestone;
  onClose: () => void;
}) {
  const left = project.contractValue - project.milestones.reduce((sum, m) => sum + m.amount, 0);
  const [name, setName] = useState(milestone?.name ?? "");
  const [dueDate, setDueDate] = useState(milestone?.dueDate ?? "");
  const [amount, setAmount] = useState(asText(milestone?.amount ?? Math.max(0, left))); // the rest of the price
  const save = () => {
    const details = { name: name.trim(), dueDate, amount: parseAmount(amount) };
    return milestone
      ? projectsApi.updateMilestone(project.code, milestone.id, details)
      : projectsApi.addMilestone(project.code, details);
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={milestone ? msg("party.edit", { name: milestone.name }) : msg("prj.milestone.new")}
      submitLabel={msg("prj.milestone.save")}
      action={save}
      refresh={refresh}
      onDone={saved(name.trim())}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={name} maxLength={200} onChange={(e) => setName(e.target.value)} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("doc.due")} required>
          <Input type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
        </Field>
        <Field label={msg("doc.amount")} required hint={msg("prj.beforeTax")}>
          <AmountInput value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
      </div>
    </ActionDialog>
  );
}

const costTypes: CostType[] = ["Material", "Expense", "Subcontract", "Labour", "Other"];

export function CostDialog({ project, onClose }: { project: Project; onClose: () => void }) {
  const tasks = project.tasks.filter((t) => !t.closed);
  const [form, setForm] = useState({
    task: tasks[0]?.code ?? "",
    date: today(),
    type: "Expense" as CostType,
    description: "",
    amount: "",
    billable: true,
    markup: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const recharged = project.billing === "TimeAndMaterials";
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("prj.cost.new")}
      description={msg("prj.cost.newBody")}
      submitLabel={msg("prj.cost.save")}
      disabled={!form.task}
      action={() =>
        projectsApi.addCost(project.code, {
          taskCode: form.task,
          date: form.date,
          type: form.type,
          description: form.description.trim(),
          amount: parseAmount(form.amount),
          billable: recharged && form.billable,
          markupPercent: recharged && form.billable ? orNothing(form.markup) : 0,
        })
      }
      refresh={refresh}
      onDone={saved(form.description.trim())}
    >
      <Field label={msg("prj.what")} required>
        <Input
          value={form.description}
          maxLength={300}
          onChange={(e) => set({ description: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("prj.task")} required>
          <Select value={form.task} onChange={(e) => set({ task: e.target.value })}>
            {tasks.map((t) => (
              <option key={t.code} value={t.code}>
                {t.name}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("prj.costType")} required>
          <Select value={form.type} onChange={(e) => set({ type: e.target.value as CostType })}>
            {costTypes.map((t) => (
              <option key={t} value={t}>
                {msg(`prj.cost.${t}`)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("ledger.journal.date")} required>
          <Input type="date" value={form.date} onChange={(e) => set({ date: e.target.value })} />
        </Field>
        <Field label={msg("doc.amount")} required>
          <AmountInput value={form.amount} onChange={(e) => set({ amount: e.target.value })} />
        </Field>
      </div>
      {recharged && (
        <Checkbox
          label={msg("prj.billIt")}
          checked={form.billable}
          onCheckedChange={(on) => set({ billable: on === true })}
        />
      )}
      {recharged && form.billable && (
        <Field label={msg("prj.markup")} hint={msg("prj.markupHint")} className="max-w-40">
          <AmountInput value={form.markup} onChange={(e) => set({ markup: e.target.value })} />
        </Field>
      )}
    </ActionDialog>
  );
}
