"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { Field, Input, Select, SuggestInput, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { legalApi, type Obligation } from "@/lib/api/legal/legal";
import { formatDate, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, useChoices, useObligations } from "./shared";

const frequencies: Obligation["frequency"][] = ["OneOff", "Monthly", "Quarterly", "HalfYearly", "Annually"];

/** Leave `obligation` out to add a new one. */
export function ObligationDialog({
  obligation: o,
  onClose,
  onSaved,
}: {
  obligation?: Obligation;
  onClose: () => void;
  onSaved?: (saved: Obligation) => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const { data: others = [] } = useObligations();
  const [form, setForm] = useState({
    title: o?.title ?? "",
    authority: o?.authority ?? "",
    owner: o ? (o.owner ?? "") : userName,
    frequency: o?.frequency ?? "Annually",
    due: o?.nextDueDate ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={o ? msg("party.edit", { name: o.number }) : msg("legal.obligation.new")}
      submitLabel={msg("legal.obligation.save")}
      action={() => {
        const details = {
          title: form.title.trim(),
          authority: orNull(form.authority),
          owner: orNull(form.owner),
          frequency: form.frequency,
        };
        return o
          ? legalApi.updateObligation(o.id, { ...details, nextDueDate: form.due })
          : legalApi.addObligation({ ...details, firstDueDate: form.due });
      }}
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.number }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("legal.title")} required hint={msg("legal.obligation.titleHint")}>
        <Input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
      </Field>
      <Field label={msg("legal.obligation.authority")} hint={msg("legal.obligation.authorityHint")}>
        <SuggestInput
          suggestions={others.map((x) => x.authority)}
          value={form.authority}
          maxLength={200}
          onChange={(e) => set({ authority: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.obligation.frequency")} required>
          <Select
            value={form.frequency}
            onChange={(e) => set({ frequency: e.target.value as Obligation["frequency"] })}
          >
            {frequencies.map((f) => (
              <option key={f} value={f}>
                {msg(`legal.every.${f}`)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("legal.obligation.due")} required>
          <Input type="date" value={form.due} onChange={(e) => set({ due: e.target.value })} />
        </Field>
      </div>
      <Field label={msg("legal.owner")} hint={msg("legal.ownerHint")}>
        <PersonSelect people={choices?.people} value={form.owner} onChange={(owner) => set({ owner })} />
      </Field>
    </ActionDialog>
  );
}

export function CompleteDialog({ obligation: o, onClose }: { obligation: Obligation; onClose: () => void }) {
  const [form, setForm] = useState({ on: today(), evidence: "", note: "" });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("legal.obligation.complete")}: ${o.title}`}
      description={
        o.nextDueDate &&
        msg(o.frequency === "OneOff" ? "legal.obligation.completeOnce" : "legal.obligation.completeBody", {
          date: formatDate(o.nextDueDate),
        })
      }
      submitLabel={msg("legal.obligation.complete")}
      action={() =>
        legalApi.complete(o.id, {
          completedOn: form.on,
          evidenceReference: orNull(form.evidence),
          note: orNull(form.note),
        })
      }
      refresh={refresh}
    >
      <Field label={msg("legal.obligation.completedOn")} required>
        <Input type="date" max={today()} value={form.on} onChange={(e) => set({ on: e.target.value })} />
      </Field>
      <Field label={msg("legal.obligation.evidence")} hint={msg("legal.obligation.evidenceHint")}>
        <Input value={form.evidence} maxLength={100} onChange={(e) => set({ evidence: e.target.value })} />
      </Field>
      <Field label={msg("ledger.col.memo")}>
        <Textarea
          rows={2}
          maxLength={1000}
          value={form.note}
          onChange={(e) => set({ note: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}
