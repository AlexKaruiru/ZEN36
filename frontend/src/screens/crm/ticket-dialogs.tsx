"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { Combobox, Field, Input, Select, SuggestInput, Textarea, toast } from "@/components/ui";
import { crmApi, type Ticket } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { CrmAccountSelect, refresh, useChoices } from "./shared";

const priorities: Ticket["priority"][] = ["Low", "Normal", "High", "Urgent"];

/** `accountId` when the account is known. */
export function TicketDialog({
  accountId,
  onClose,
  onSaved,
}: {
  accountId?: string;
  onClose: () => void;
  onSaved: (saved: Ticket) => void;
}) {
  const { data: choices } = useChoices();
  const { data: others = [] } = useQuery({
    queryKey: ["crm", "tickets"],
    queryFn: () => crmApi.tickets(),
  });
  const [form, setForm] = useState({
    account: accountId ?? "",
    contact: "",
    subject: "",
    description: "",
    category: "",
    priority: "Normal" as Ticket["priority"],
    assignedTo: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const { data: contacts = [] } = useQuery({
    queryKey: ["crm", "contacts", form.account],
    queryFn: () => crmApi.contacts(form.account),
    enabled: Boolean(form.account),
  });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("crm.ticket.new")}
      submitLabel={msg("crm.ticket.save")}
      action={() =>
        crmApi.addTicket({
          accountId: form.account || null,
          contactId: form.contact || null,
          subject: form.subject.trim(),
          description: orNull(form.description),
          category: orNull(form.category),
          priority: form.priority,
          assignedTo: orNull(form.assignedTo),
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.number }));
        onSaved(saved);
      }}
    >
      {!accountId && (
        <Field label={msg("crm.account.one")}>
          <CrmAccountSelect value={form.account} onChange={(account) => set({ account, contact: "" })} />
        </Field>
      )}
      {contacts.length > 0 && (
        <Field label={msg("crm.contact.one")}>
          <Combobox
            options={contacts.map((c) => ({
              value: c.id,
              label: c.fullName,
              hint: c.jobTitle ?? undefined,
            }))}
            placeholder={msg("crm.contact.pick")}
            value={form.contact}
            onChange={(contact) => set({ contact })}
          />
        </Field>
      )}
      <Field label={msg("crm.subject")} required>
        <Input value={form.subject} maxLength={200} onChange={(e) => set({ subject: e.target.value })} />
      </Field>
      <Field label={msg("crm.description")}>
        <Textarea
          rows={4}
          maxLength={2000}
          value={form.description}
          onChange={(e) => set({ description: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("crm.priority")} required hint={msg("crm.priorityHint")}>
          <Select
            value={form.priority}
            onChange={(e) => set({ priority: e.target.value as Ticket["priority"] })}
          >
            {priorities.map((p) => (
              <option key={p} value={p}>
                {msg(`crm.priority.${p}`)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("crm.category")}>
          <SuggestInput
            suggestions={others.map((t) => t.category)}
            value={form.category}
            maxLength={50}
            onChange={(e) => set({ category: e.target.value })}
          />
        </Field>
      </div>
      <Field label={msg("crm.assignedTo")} hint={msg("crm.assignLater")}>
        <PersonSelect
          people={choices?.people}
          value={form.assignedTo}
          onChange={(assignedTo) => set({ assignedTo })}
        />
      </Field>
    </ActionDialog>
  );
}

export function AssignDialog({ ticket, onClose }: { ticket: Ticket; onClose: () => void }) {
  const { data: choices } = useChoices();
  const [who, setWho] = useState(ticket.assignedTo ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("crm.assign")}: ${ticket.number}`}
      submitLabel={msg("crm.assign")}
      disabled={!who.trim()}
      action={() => crmApi.assign(ticket.id, who.trim())}
      refresh={refresh}
    >
      <Field label={msg("crm.assignedTo")} required>
        <PersonSelect people={choices?.people} value={who} onChange={setWho} />
      </Field>
    </ActionDialog>
  );
}

const steps = {
  resolve: { max: 1000, call: crmApi.resolve },
  reopen: { max: 1900, call: crmApi.reopen },
};

/** Resolving says what was done; opening it again says what is still wrong. */
export function StepDialog({
  ticket,
  step,
  onClose,
}: {
  ticket: Ticket;
  step: keyof typeof steps;
  onClose: () => void;
}) {
  const [text, setText] = useState("");
  const { max, call } = steps[step];
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg(`crm.${step}`)}: ${ticket.number}`}
      description={msg(`crm.${step}Body`)}
      submitLabel={msg(`crm.${step}`)}
      action={() => call(ticket.id, text.trim())}
      refresh={refresh}
    >
      <Field label={msg(`crm.${step}Text`)} required>
        <Textarea rows={3} maxLength={max} value={text} onChange={(e) => setText(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
