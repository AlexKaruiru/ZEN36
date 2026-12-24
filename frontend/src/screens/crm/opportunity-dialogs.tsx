"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { AmountInput, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { crmApi, type Opportunity, type Stage } from "@/lib/api/crm/crm";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { CrmAccountSelect, openStages, refresh, stageText, useChoices } from "./shared";

interface Money {
  amount: string;
  currency: string;
  expectedClose: string;
}

/** What it is worth and when it may be decided. */
export function MoneyFields({
  value,
  onChange,
}: {
  value: Money;
  onChange: (patch: Partial<Money>) => void;
}) {
  return (
    <>
      <div className="grid grid-cols-[1fr_6rem] gap-4">
        <Field label={msg("crm.amount")} required>
          <AmountInput value={value.amount} onChange={(e) => onChange({ amount: e.target.value })} />
        </Field>
        <Field label={msg("doc.currency")} required>
          <Input
            value={value.currency}
            minLength={3}
            maxLength={3}
            pattern="[A-Z]{3}"
            title={msg("crm.currencyHint")}
            autoComplete="off"
            onChange={(e) => onChange({ currency: e.target.value.toUpperCase() })}
          />
        </Field>
      </div>
      <Field label={msg("crm.expectedClose")}>
        <Input
          type="date"
          value={value.expectedClose}
          onChange={(e) => onChange({ expectedClose: e.target.value })}
        />
      </Field>
    </>
  );
}

/** Empty = the usual chance of the stage. */
function ChanceField({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  return (
    <Field label={msg("crm.chance")} hint={msg("crm.chanceHint")}>
      <Input
        type="number"
        min={0}
        max={100}
        step={1}
        value={value}
        onChange={(e) => onChange(e.target.value)}
      />
    </Field>
  );
}
const chance = (text: string) => (text.trim() ? Number(text) : null);

/** Leave `opportunity` out to add a new one; `accountId` when the account is known. */
export function OpportunityDialog({
  opportunity,
  accountId = "",
  onClose,
  onSaved,
}: {
  opportunity?: Opportunity;
  accountId?: string;
  onClose: () => void;
  onSaved?: (saved: Opportunity) => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const [form, setForm] = useState({
    account: accountId,
    title: opportunity?.title ?? "",
    amount: opportunity?.amount.toString() ?? "",
    currency: opportunity?.currencyCode ?? "",
    expectedClose: opportunity?.expectedClose ?? "",
    stage: "Prospecting" as Stage,
    chance: opportunity?.probability.toString() ?? "",
    owner: opportunity ? (opportunity.owner ?? "") : userName,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const currency = form.currency || (choices?.currencyCode ?? "");
  const save = () => {
    const details = {
      title: form.title.trim(),
      amount: parseAmount(form.amount),
      currencyCode: currency,
      probability: chance(form.chance),
      expectedClose: form.expectedClose || null,
      owner: orNull(form.owner),
    };
    return opportunity
      ? crmApi.updateOpportunity(opportunity.id, details)
      : crmApi.addOpportunity({ ...details, accountId: form.account, stage: form.stage });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={opportunity ? msg("party.edit", { name: opportunity.title }) : msg("crm.opportunity.new")}
      submitLabel={msg("crm.opportunity.save")}
      disabled={!opportunity && !form.account}
      action={save}
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.title }));
        onSaved?.(saved);
      }}
    >
      {!opportunity && !accountId && (
        <Field label={msg("crm.account.one")} required>
          <CrmAccountSelect value={form.account} onChange={(account) => set({ account })} />
        </Field>
      )}
      <Field label={msg("crm.opportunity.title")} required hint={msg("crm.opportunity.titleHint")}>
        <Input value={form.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
      </Field>
      <MoneyFields value={{ ...form, currency }} onChange={set} />
      <div className="grid gap-4 sm:grid-cols-2">
        {!opportunity && (
          <Field label={msg("crm.stage")} required>
            <Select value={form.stage} onChange={(e) => set({ stage: e.target.value as Stage })}>
              {openStages.map((s) => (
                <option key={s} value={s}>
                  {stageText(s)}
                </option>
              ))}
            </Select>
          </Field>
        )}
        <ChanceField value={form.chance} onChange={(value) => set({ chance: value })} />
      </div>
      <Field label={msg("crm.owner")} hint={msg("crm.dealOwnerHint")}>
        <PersonSelect people={choices?.people} value={form.owner} onChange={(owner) => set({ owner })} />
      </Field>
    </ActionDialog>
  );
}

export function MoveDialog({
  opportunity,
  to,
  onClose,
}: {
  opportunity: Opportunity;
  /** Chosen already, on the pipeline. */
  to?: Stage;
  onClose: () => void;
}) {
  const others = openStages.filter((s) => s !== opportunity.stage);
  const following = openStages[openStages.indexOf(opportunity.stage) + 1];
  const [stage, setStage] = useState<Stage>(to ?? following ?? "Proposal");
  const [percent, setPercent] = useState("");
  const [note, setNote] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("crm.move")}: ${opportunity.title}`}
      submitLabel={msg("crm.move")}
      action={() =>
        crmApi.moveStage(opportunity.id, { stage, probability: chance(percent), note: orNull(note) })
      }
      refresh={refresh}
      onDone={(o) => toast.success(msg("crm.moved", { name: o.title, stage: stageText(o.stage) }))}
    >
      <Field label={msg("crm.stage")} required>
        <Select value={stage} onChange={(e) => setStage(e.target.value as Stage)}>
          {others.map((s) => (
            <option key={s} value={s}>
              {stageText(s)}
            </option>
          ))}
        </Select>
      </Field>
      <ChanceField value={percent} onChange={setPercent} />
      <Field label={msg("ledger.col.memo")}>
        <Textarea rows={2} maxLength={500} value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** Won or lost: the end of it. */
export function EndDialog({
  opportunity,
  won,
  onClose,
}: {
  opportunity: Opportunity;
  won: boolean;
  onClose: () => void;
}) {
  const [text, setText] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg(won ? "crm.win" : "crm.lose")}: ${opportunity.title}`}
      description={msg(won ? "crm.winBody" : "crm.loseBody")}
      submitLabel={msg(won ? "crm.win" : "crm.lose")}
      danger={!won}
      action={() =>
        won ? crmApi.win(opportunity.id, orNull(text)) : crmApi.lose(opportunity.id, text.trim())
      }
      refresh={refresh}
      onDone={(o) => toast.success(msg("crm.moved", { name: o.title, stage: stageText(o.stage) }))}
    >
      <Field label={msg(won ? "ledger.col.memo" : "crm.reason")} required={!won}>
        <Textarea rows={3} maxLength={500} value={text} onChange={(e) => setText(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}
