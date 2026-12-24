"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Field, Input, Select, SuggestInput, Textarea, toast } from "@/components/ui";
import { type LegalCase, legalApi } from "@/lib/api/legal/legal";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, useCases } from "./shared";

const roles: LegalCase["ourRole"][] = ["Plaintiff", "Defendant", "Other"];

/** Leave `legalCase` out to add a new one. */
export function CaseDialog({
  legalCase: c,
  onClose,
  onSaved,
}: {
  legalCase?: LegalCase;
  onClose: () => void;
  onSaved?: (saved: LegalCase) => void;
}) {
  const { data: others = [] } = useCases();
  const [form, setForm] = useState({
    title: c?.title ?? "",
    type: c?.caseType ?? "",
    forum: c?.forum ?? "",
    reference: c?.courtReference ?? "",
    opposing: c?.opposingParty ?? "",
    role: c?.ourRole ?? "Defendant",
    counsel: c?.counsel ?? "",
    exposure: c?.exposure?.toString() ?? "",
    opened: c?.openedOn ?? today(),
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={c ? msg("party.edit", { name: c.number }) : msg("legal.case.new")}
      submitLabel={msg("legal.case.save")}
      action={() =>
        legalApi.saveCase(c?.id, {
          title: form.title.trim(),
          caseType: orNull(form.type),
          forum: orNull(form.forum),
          courtReference: orNull(form.reference),
          opposingParty: orNull(form.opposing),
          ourRole: form.role,
          counsel: orNull(form.counsel),
          exposure: form.exposure.trim() ? parseAmount(form.exposure) : null,
          openedOn: form.opened,
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.number }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("legal.title")} required hint={msg("legal.case.titleHint")}>
        <Input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.case.opposing")}>
          <Input value={form.opposing} maxLength={200} onChange={(e) => set({ opposing: e.target.value })} />
        </Field>
        <Field label={msg("legal.case.role")} required>
          <Select value={form.role} onChange={(e) => set({ role: e.target.value as LegalCase["ourRole"] })}>
            {roles.map((r) => (
              <option key={r} value={r}>
                {msg(`legal.role.${r}`)}
              </option>
            ))}
          </Select>
        </Field>
        <Field label={msg("legal.case.forum")} hint={msg("legal.case.forumHint")}>
          <SuggestInput
            suggestions={others.map((o) => o.forum)}
            value={form.forum}
            maxLength={200}
            onChange={(e) => set({ forum: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.case.reference")}>
          <Input
            value={form.reference}
            maxLength={100}
            onChange={(e) => set({ reference: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.type")} hint={msg("legal.case.typeHint")}>
          <SuggestInput
            suggestions={others.map((o) => o.caseType)}
            value={form.type}
            maxLength={50}
            onChange={(e) => set({ type: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.case.counsel")}>
          <SuggestInput
            suggestions={others.map((o) => o.counsel)}
            value={form.counsel}
            maxLength={200}
            onChange={(e) => set({ counsel: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.case.exposure")} hint={msg("legal.case.exposureHint")}>
          <AmountInput value={form.exposure} onChange={(e) => set({ exposure: e.target.value })} />
        </Field>
        <Field label={msg("legal.case.opened")} required>
          <Input
            type="date"
            max={today()}
            value={form.opened}
            onChange={(e) => set({ opened: e.target.value })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}

/** A hearing, a filing or another step, and what comes next. */
export function EventDialog({ legalCase: c, onClose }: { legalCase: LegalCase; onClose: () => void }) {
  const [form, setForm] = useState({ on: today(), what: "", nextOn: "", next: "" });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("legal.event.new")}: ${c.number}`}
      submitLabel={msg("legal.event.save")}
      action={() =>
        legalApi.addEvent(c.id, {
          eventDate: form.on,
          description: form.what.trim(),
          nextActionOn: form.nextOn || null,
          nextAction: orNull(form.next),
        })
      }
      refresh={refresh}
    >
      <Field label={msg("ledger.journal.date")} required>
        <Input type="date" max={today()} value={form.on} onChange={(e) => set({ on: e.target.value })} />
      </Field>
      <Field label={msg("legal.event.what")} required hint={msg("legal.event.whatHint")}>
        <Textarea
          rows={3}
          maxLength={1000}
          value={form.what}
          onChange={(e) => set({ what: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-[1fr_2fr]">
        <Field label={msg("legal.event.nextOn")} required={Boolean(form.next.trim())}>
          <Input
            type="date"
            min={form.on}
            value={form.nextOn}
            onChange={(e) => set({ nextOn: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.event.next")} hint={msg("legal.event.nextHint")}>
          <Input value={form.next} maxLength={500} onChange={(e) => set({ next: e.target.value })} />
        </Field>
      </div>
    </ActionDialog>
  );
}

export function CloseCaseDialog({ legalCase: c, onClose }: { legalCase: LegalCase; onClose: () => void }) {
  const [on, setOn] = useState(today());
  const [outcome, setOutcome] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("legal.case.close")}: ${c.number}`}
      description={msg("legal.case.closeBody")}
      submitLabel={msg("legal.case.close")}
      action={() => legalApi.closeCase(c.id, { closedOn: on, outcome: outcome.trim() })}
      refresh={refresh}
    >
      <Field label={msg("legal.case.closedOn")} required>
        <Input
          type="date"
          min={c.openedOn}
          max={today()}
          value={on}
          onChange={(e) => setOn(e.target.value)}
        />
      </Field>
      <Field label={msg("legal.case.outcome")} required>
        <Textarea rows={3} maxLength={1000} value={outcome} onChange={(e) => setOutcome(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
