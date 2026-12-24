"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { AmountInput, Field, Input, SuggestInput, Switch, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { type Contract, legalApi } from "@/lib/api/legal/legal";
import { formatDate, parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, useChoices, useContracts } from "./shared";

/** Leave `contract` out to add a new one; one that still waits for approval can be corrected. */
export function ContractDialog({
  contract,
  onClose,
  onSaved,
}: {
  contract?: Contract;
  onClose: () => void;
  onSaved?: (saved: Contract) => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const { data: others = [] } = useContracts();
  const [form, setForm] = useState({
    title: contract?.title ?? "",
    counterparty: contract?.counterparty ?? "",
    type: contract?.contractType ?? "",
    owner: contract ? (contract.owner ?? "") : userName,
    value: contract?.value?.toString() ?? "",
    currency: contract?.currencyCode ?? "",
    start: contract?.startDate ?? today(),
    end: contract?.endDate ?? "",
    notice: contract?.noticeDays.toString() ?? "30",
    renews: contract?.autoRenew ?? false,
    term: contract?.renewalTermMonths?.toString() ?? "12",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const currency = form.currency || (choices?.currencyCode ?? "");
  const hasValue = Boolean(form.value.trim());
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={contract ? msg("party.edit", { name: contract.number }) : msg("legal.contract.new")}
      description={contract && msg("legal.contract.correctBody")}
      submitLabel={msg("legal.contract.save")}
      action={() =>
        legalApi.saveContract(contract?.id, {
          title: form.title.trim(),
          counterparty: form.counterparty.trim(),
          contractType: orNull(form.type),
          owner: orNull(form.owner),
          value: hasValue ? parseAmount(form.value) : null,
          currencyCode: hasValue ? currency : null,
          startDate: form.start,
          endDate: form.end || null,
          noticeDays: Number(form.notice),
          autoRenew: form.renews,
          renewalTermMonths: form.renews ? Number(form.term) : null,
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toast.success(
          msg(saved.status === "Pending" ? "doc.sentForApproval" : "party.saved", {
            number: saved.number,
            name: saved.number,
          }),
        );
        onSaved?.(saved);
      }}
    >
      <Field label={msg("legal.title")} required hint={msg("legal.contract.titleHint")}>
        <Input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
      </Field>
      <Field label={msg("legal.counterparty")} required>
        <SuggestInput
          suggestions={others.map((c) => c.counterparty)}
          value={form.counterparty}
          maxLength={200}
          onChange={(e) => set({ counterparty: e.target.value })}
        />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.type")} hint={msg("legal.contract.typeHint")}>
          <SuggestInput
            suggestions={others.map((c) => c.contractType)}
            value={form.type}
            maxLength={50}
            onChange={(e) => set({ type: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.owner")} hint={msg("legal.ownerHint")}>
          <PersonSelect people={choices?.people} value={form.owner} onChange={(owner) => set({ owner })} />
        </Field>
      </div>
      <div className="grid grid-cols-[1fr_6rem] gap-4">
        <Field label={msg("legal.value")}>
          <AmountInput value={form.value} onChange={(e) => set({ value: e.target.value })} />
        </Field>
        <Field label={msg("doc.currency")} required={hasValue}>
          <Input
            value={currency}
            minLength={3}
            maxLength={3}
            pattern="[A-Z]{3}"
            title={msg("crm.currencyHint")}
            autoComplete="off"
            onChange={(e) => set({ currency: e.target.value.toUpperCase() })}
          />
        </Field>
      </div>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("legal.starts")} required>
          <Input type="date" value={form.start} onChange={(e) => set({ start: e.target.value })} />
        </Field>
        <Field label={msg("legal.ends")} hint={msg("legal.endHint")} required={form.renews}>
          <Input
            type="date"
            min={form.start}
            value={form.end}
            onChange={(e) => set({ end: e.target.value })}
          />
        </Field>
        <Field label={msg("legal.noticeDays")} hint={msg("legal.noticeHint")} required>
          <Input
            type="number"
            min={0}
            max={3650}
            step={1}
            value={form.notice}
            onChange={(e) => set({ notice: e.target.value })}
          />
        </Field>
        {form.renews && (
          <Field label={msg("legal.termMonths")} required>
            <Input
              type="number"
              min={1}
              max={120}
              step={1}
              value={form.term}
              onChange={(e) => set({ term: e.target.value })}
            />
          </Field>
        )}
      </div>
      <Switch
        checked={form.renews}
        onCheckedChange={(renews) => set({ renews })}
        label={msg("legal.autoRenew")}
      />
    </ActionDialog>
  );
}

/** A later end date, or one more term when the contract names one. */
export function RenewDialog({ contract: c, onClose }: { contract: Contract; onClose: () => void }) {
  const [end, setEnd] = useState("");
  const [note, setNote] = useState("");
  const months = c.renewalTermMonths;
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("legal.renew")}: ${c.number}`}
      description={c.endDate && msg("legal.renewBody", { date: formatDate(c.endDate) })}
      submitLabel={msg("legal.renew")}
      action={() => legalApi.renew(c.id, { newEndDate: end || null, note: orNull(note) })}
      refresh={refresh}
    >
      <Field
        label={msg("legal.newEnd")}
        required={!months}
        hint={months ? msg("legal.newEndHint", { count: months }) : undefined}
      >
        <Input
          type="date"
          min={c.endDate ?? undefined}
          value={end}
          onChange={(e) => setEnd(e.target.value)}
        />
      </Field>
      <Field label={msg("ledger.col.memo")}>
        <Textarea rows={2} maxLength={1000} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

export function TerminateDialog({ contract: c, onClose }: { contract: Contract; onClose: () => void }) {
  const [on, setOn] = useState(today());
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("legal.terminate")}: ${c.number}`}
      description={msg("legal.terminateBody")}
      submitLabel={msg("legal.terminate")}
      danger
      action={() => legalApi.terminate(c.id, { terminatedOn: on, reason: reason.trim() })}
      refresh={refresh}
    >
      <Field label={msg("legal.terminateOn")} required>
        <Input type="date" min={c.startDate} value={on} onChange={(e) => setOn(e.target.value)} />
      </Field>
      <Field label={msg("approval.reason")} required>
        <Textarea rows={3} maxLength={1000} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
