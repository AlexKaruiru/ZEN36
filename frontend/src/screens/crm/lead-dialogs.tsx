"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { AmountInput, Checkbox, Field, Input, SuggestInput, Textarea, toast } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import { crmApi, type Lead } from "@/lib/api/crm/crm";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { ReachFields } from "./account-dialogs";
import { MoneyFields } from "./opportunity-dialogs";
import { CrmAccountSelect, refresh, useAccounts, useChoices, useLeads } from "./shared";

/** Leave `lead` out to add a new one. */
export function LeadDialog({
  lead,
  onClose,
  onSaved,
}: {
  lead?: Lead;
  onClose: () => void;
  onSaved?: (saved: Lead) => void;
}) {
  const { userName } = useWorkspace();
  const { data: choices } = useChoices();
  const { data: others = [] } = useLeads();
  const [form, setForm] = useState({
    fullName: lead?.fullName ?? "",
    company: lead?.company ?? "",
    email: lead?.email ?? "",
    phone: lead?.phone ?? "",
    source: lead?.source ?? "",
    owner: lead ? (lead.owner ?? "") : userName,
    value: lead?.estimatedValue?.toString() ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={lead ? msg("party.edit", { name: lead.fullName }) : msg("crm.lead.new")}
      submitLabel={msg("crm.lead.save")}
      action={() =>
        crmApi.saveLead(lead?.id, {
          fullName: form.fullName.trim(),
          company: orNull(form.company),
          email: orNull(form.email),
          phone: orNull(form.phone),
          source: orNull(form.source),
          owner: orNull(form.owner),
          estimatedValue: form.value.trim() ? parseAmount(form.value) : null,
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.fullName }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("crm.person")} required>
        <Input value={form.fullName} maxLength={200} onChange={(e) => set({ fullName: e.target.value })} />
      </Field>
      <Field label={msg("crm.company")}>
        <Input value={form.company} maxLength={200} onChange={(e) => set({ company: e.target.value })} />
      </Field>
      <ReachFields value={form} onChange={set} />
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label={msg("crm.source")} hint={msg("crm.sourceHint")}>
          <SuggestInput
            suggestions={others.map((l) => l.source)}
            value={form.source}
            maxLength={50}
            onChange={(e) => set({ source: e.target.value })}
          />
        </Field>
        <Field label={msg("crm.lead.value")}>
          <AmountInput value={form.value} onChange={(e) => set({ value: e.target.value })} />
        </Field>
      </div>
      <Field label={msg("crm.owner")} hint={msg("crm.ownerHint")}>
        <PersonSelect people={choices?.people} value={form.owner} onChange={(owner) => set({ owner })} />
      </Field>
    </ActionDialog>
  );
}

export function DisqualifyDialog({ lead, onClose }: { lead: Lead; onClose: () => void }) {
  const [reason, setReason] = useState("");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("crm.disqualify")}: ${lead.fullName}`}
      description={msg("crm.disqualifyBody")}
      submitLabel={msg("crm.disqualify")}
      danger
      action={() => crmApi.disqualify(lead.id, reason.trim())}
      refresh={refresh}
    >
      <Field label={msg("crm.reason")} required>
        <Textarea rows={3} maxLength={500} value={reason} onChange={(e) => setReason(e.target.value)} />
      </Field>
    </ActionDialog>
  );
}

/** The lead becomes an account with a contact, and usually an opportunity. */
export function ConvertDialog({
  lead,
  onClose,
  onDone,
}: {
  lead: Lead;
  onClose: () => void;
  onDone: (converted: Lead) => void;
}) {
  const { data: choices } = useChoices();
  const { data: accounts } = useAccounts();
  const name = lead.company ?? lead.fullName;
  const known = accounts?.find((a) => a.name.toLowerCase() === name.toLowerCase());
  const [chosen, setChosen] = useState<string | null>(null);
  const account = chosen ?? known?.id ?? "";
  const [withDeal, setWithDeal] = useState(true);
  const [deal, setDeal] = useState({
    title: "",
    amount: lead.estimatedValue?.toString() ?? "",
    currency: "",
    expectedClose: "",
  });
  const set = (patch: Partial<typeof deal>) => setDeal((d) => ({ ...d, ...patch }));
  const currency = deal.currency || (choices?.currencyCode ?? "");
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg("crm.convert")}: ${lead.fullName}`}
      description={msg("crm.convertBody")}
      submitLabel={msg("crm.convert")}
      disabled={!accounts}
      action={() =>
        crmApi.convert(lead.id, {
          accountId: account || null,
          ...(withDeal && {
            opportunityTitle: deal.title.trim(),
            amount: parseAmount(deal.amount),
            currencyCode: currency,
            expectedClose: deal.expectedClose || null,
          }),
        })
      }
      refresh={refresh}
      onDone={onDone}
    >
      <Field
        label={msg("crm.account.one")}
        hint={account ? msg("crm.convertInto") : msg("crm.convertNew", { name })}
      >
        <CrmAccountSelect placeholder={msg("crm.account.makeNew")} value={account} onChange={setChosen} />
      </Field>
      <Checkbox
        checked={withDeal}
        onCheckedChange={(on) => setWithDeal(on === true)}
        label={msg("crm.convertDeal")}
      />
      {withDeal && (
        <>
          <Field label={msg("crm.opportunity.title")} required hint={msg("crm.opportunity.titleHint")}>
            <Input value={deal.title} maxLength={200} onChange={(e) => set({ title: e.target.value })} />
          </Field>
          <MoneyFields value={{ ...deal, currency }} onChange={set} />
        </>
      )}
    </ActionDialog>
  );
}
