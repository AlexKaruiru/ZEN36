"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { PersonSelect } from "@/components/choice-select";
import { PartySelect, receivables } from "@/components/ledger/trade";
import { Field, Input, SuggestInput, toast } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Contact, type CrmAccount, crmApi } from "@/lib/api/crm/crm";
import { msg } from "@/lib/i18n/msg";
import { orNull } from "@/lib/text";
import { refresh, useAccounts, useChoices } from "./shared";

/** Leave `account` out to add a new one. */
export function AccountDialog({
  account,
  onClose,
  onSaved,
}: {
  account?: CrmAccount;
  onClose: () => void;
  onSaved?: (saved: CrmAccount) => void;
}) {
  const { userName } = useWorkspace();
  const seesCustomers = useCan("fin.ar.view");
  const { data: choices } = useChoices();
  const { data: others = [] } = useAccounts();
  const [form, setForm] = useState({
    name: account?.name ?? "",
    industry: account?.industry ?? "",
    email: account?.email ?? "",
    phone: account?.phone ?? "",
    website: account?.website ?? "",
    owner: account ? (account.owner ?? "") : userName,
    customer: account?.customerCode ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={account ? msg("party.edit", { name: account.name }) : msg("crm.account.new")}
      submitLabel={msg("crm.account.save")}
      action={() =>
        crmApi.saveAccount(account?.id, {
          name: form.name.trim(),
          industry: orNull(form.industry),
          email: orNull(form.email),
          phone: orNull(form.phone),
          website: orNull(form.website),
          owner: orNull(form.owner),
          customerCode: orNull(form.customer),
        })
      }
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      <Field label={msg("crm.industry")}>
        <SuggestInput
          suggestions={others.map((a) => a.industry)}
          value={form.industry}
          maxLength={50}
          onChange={(e) => set({ industry: e.target.value })}
        />
      </Field>
      <ReachFields value={form} onChange={set} />
      <Field label={msg("crm.website")}>
        <Input value={form.website} maxLength={200} onChange={(e) => set({ website: e.target.value })} />
      </Field>
      <Field label={msg("crm.owner")} hint={msg("crm.ownerHint")}>
        <PersonSelect people={choices?.people} value={form.owner} onChange={(owner) => set({ owner })} />
      </Field>
      <Field label={msg("crm.customer")} hint={msg("crm.customerHint")}>
        {seesCustomers ? (
          <PartySelect
            side={receivables}
            includeInactive
            value={form.customer}
            onChange={(customer) => set({ customer })}
          />
        ) : (
          <Input
            value={form.customer}
            maxLength={50}
            onChange={(e) => set({ customer: e.target.value.toUpperCase() })}
          />
        )}
      </Field>
    </ActionDialog>
  );
}

/** Email and phone side by side. */
export function ReachFields({
  value,
  onChange,
}: {
  value: { email: string; phone: string };
  onChange: (patch: { email?: string; phone?: string }) => void;
}) {
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <Field label={msg("org.email")}>
        <Input
          type="email"
          value={value.email}
          maxLength={254}
          onChange={(e) => onChange({ email: e.target.value })}
        />
      </Field>
      <Field label={msg("org.phone")}>
        <Input
          type="tel"
          value={value.phone}
          maxLength={30}
          onChange={(e) => onChange({ phone: e.target.value })}
        />
      </Field>
    </div>
  );
}

/** Leave `contact` out to add a new one. */
export function ContactDialog({
  account,
  contact,
  onClose,
}: {
  account: CrmAccount;
  contact?: Contact;
  onClose: () => void;
}) {
  const [form, setForm] = useState({
    fullName: contact?.fullName ?? "",
    jobTitle: contact?.jobTitle ?? "",
    email: contact?.email ?? "",
    phone: contact?.phone ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = () => {
    const details = {
      fullName: form.fullName.trim(),
      jobTitle: orNull(form.jobTitle),
      email: orNull(form.email),
      phone: orNull(form.phone),
    };
    return contact
      ? crmApi.updateContact(contact.id, details)
      : crmApi.addContact({ ...details, accountId: account.id });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={contact ? msg("party.edit", { name: contact.fullName }) : msg("crm.contact.new")}
      description={account.name}
      submitLabel={msg("crm.contact.save")}
      action={save}
      refresh={refresh}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.fullName }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.fullName} maxLength={200} onChange={(e) => set({ fullName: e.target.value })} />
      </Field>
      <Field label={msg("crm.jobTitle")}>
        <Input value={form.jobTitle} maxLength={100} onChange={(e) => set({ jobTitle: e.target.value })} />
      </Field>
      <ReachFields value={form} onChange={set} />
    </ActionDialog>
  );
}
