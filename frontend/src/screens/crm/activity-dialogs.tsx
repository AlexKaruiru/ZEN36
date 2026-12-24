"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { Combobox, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type About, type Activity, crmApi } from "@/lib/api/crm/crm";
import { today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import {
  isOpenDeal,
  isOpenLead,
  refresh,
  useAccounts,
  useChoices,
  useLeads,
  useOpportunities,
} from "./shared";

export const kinds: Activity["kind"][] = ["Call", "Meeting", "Email", "Task", "Note"];
export const kindText = (kind: Activity["kind"]) => msg(`crm.activity.${kind}`);

/** One list of the open leads, the open opportunities and the accounts; the value is "leadId:<id>". */
function AboutSelect({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  const { data: leads } = useLeads();
  const { data: opportunities } = useOpportunities();
  const { data: accounts } = useAccounts();
  const options = [
    ...(leads ?? []).filter(isOpenLead).map((l) => ({
      value: `leadId:${l.id}`,
      label: l.company ? `${l.fullName}, ${l.company}` : l.fullName,
      hint: msg("crm.lead.one"),
    })),
    ...(opportunities ?? []).filter(isOpenDeal).map((o) => ({
      value: `opportunityId:${o.id}`,
      label: `${o.title}, ${o.accountName}`,
      hint: msg("crm.opportunity.one"),
    })),
    ...(accounts ?? []).map((a) => ({
      value: `accountId:${a.id}`,
      label: a.name,
      hint: msg("crm.account.one"),
    })),
  ];
  const ready = leads && opportunities && accounts;
  return (
    <Combobox
      options={options}
      placeholder={msg(ready ? "crm.activity.pick" : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

/** Leave `activity` out to add a new one; `about` when it is known. */
export function ActivityDialog({
  activity,
  about,
  onClose,
}: {
  activity?: Activity;
  about?: About;
  onClose: () => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    about: "",
    kind: "Call" as Activity["kind"],
    subject: activity?.subject ?? "",
    notes: activity?.notes ?? "",
    dueOn: activity ? (activity.dueOn ?? "") : today(),
    assignedTo: activity ? (activity.assignedTo ?? "") : userName,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const planned = Boolean(activity) || form.kind !== "Note"; // a note has already happened
  const save = () => {
    const details = {
      subject: form.subject.trim(),
      notes: orNull(form.notes),
      dueOn: (planned && form.dueOn) || null,
      assignedTo: planned ? orNull(form.assignedTo) : null,
    };
    if (activity) return crmApi.updateActivity(activity.id, details);
    const [key = "", id] = form.about.split(":");
    return crmApi.addActivity({ ...details, kind: form.kind, ...(about ?? { [key]: id }) });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={activity ? msg("party.edit", { name: activity.subject }) : msg("crm.activity.new")}
      submitLabel={msg("crm.activity.save")}
      disabled={!activity && !about && !form.about}
      action={save}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.subject }))}
    >
      {!activity && !about && (
        <Field label={msg("crm.about")} required>
          <AboutSelect value={form.about} onChange={(value) => set({ about: value })} />
        </Field>
      )}
      {!activity && (
        <Field label={msg("crm.kind")} required hint={!planned && msg("crm.activity.noteHint")}>
          <Select value={form.kind} onChange={(e) => set({ kind: e.target.value as Activity["kind"] })}>
            {kinds.map((k) => (
              <option key={k} value={k}>
                {kindText(k)}
              </option>
            ))}
          </Select>
        </Field>
      )}
      <Field label={msg("crm.subject")} required>
        <Input value={form.subject} maxLength={200} onChange={(e) => set({ subject: e.target.value })} />
      </Field>
      {planned && (
        <div className="grid gap-4 sm:grid-cols-2">
          <Field label={msg("crm.dueOn")}>
            <Input type="date" value={form.dueOn} onChange={(e) => set({ dueOn: e.target.value })} />
          </Field>
          <Field label={msg("crm.assignedTo")}>
            <PersonSelect
              people={choices?.people}
              value={form.assignedTo}
              onChange={(assignedTo) => set({ assignedTo })}
            />
          </Field>
        </div>
      )}
      <Field label={msg("doc.notes")}>
        <Textarea
          rows={3}
          maxLength={2000}
          value={form.notes}
          onChange={(e) => set({ notes: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}

export function DoneDialog({ activity, onClose }: { activity: Activity; onClose: () => void }) {
  const [doneOn, setDoneOn] = useState(today());
  const [outcome, setOutcome] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("crm.done")}: ${activity.subject}`}
      description={msg("crm.doneBody")}
      submitLabel={msg("crm.done")}
      action={() => crmApi.completeActivity(activity.id, { doneOn, outcome: orNull(outcome) })}
      refresh={refresh}
      onDone={(a) => toast.success(msg("party.saved", { name: a.subject }))}
    >
      <Field label={msg("crm.doneOn")} required>
        <Input type="date" max={today()} value={doneOn} onChange={(e) => setDoneOn(e.target.value)} />
      </Field>
      <Field label={msg("crm.outcome")}>
        <Textarea rows={3} maxLength={1000} value={outcome} onChange={(e) => setOutcome(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
