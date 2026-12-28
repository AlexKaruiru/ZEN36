"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AccountSelect, useCurrencies } from "@/components/ledger/pickers";
import type { Side } from "@/components/ledger/trade";
import { AmountInput, Field, Input, Select, toast } from "@/components/ui";
import type { Party } from "@/lib/api/ledger/trade";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface PartyDialogProps {
  side: Side;
  /** Leave out to add a new one. */
  party?: Party;
  onClose: () => void;
  onSaved?: (party: Party) => void;
}

/** Adds a customer or supplier, or changes one. The code, currency and account never change: postings depend on them. */
export function PartyDialog({ side, party, onClose, onSaved }: PartyDialogProps) {
  const { data: currencies = [] } = useCurrencies();
  const base = currencies.find((c) => c.isBase)?.code ?? "";
  const [form, setForm] = useState({
    code: "",
    name: party?.name ?? "",
    currencyCode: "",
    accountCode: "",
    paymentTermsDays: String(party?.paymentTermsDays ?? 30),
    creditLimit: party?.creditLimit?.toString() ?? "",
    taxNumber: party?.taxNumber ?? "",
    email: party?.email ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = () => {
    const details = {
      name: form.name.trim(),
      paymentTermsDays: Number(form.paymentTermsDays),
      creditLimit: form.creditLimit.trim() ? parseAmount(form.creditLimit) : null,
      taxNumber: form.taxNumber.trim() || null,
      email: form.email.trim() || null,
    };
    if (party) return side.api.updateParty(party.code, details);
    return side.api.createParty({
      ...details,
      code: form.code.trim(),
      currencyCode: form.currencyCode || base,
      accountCode: form.accountCode,
    });
  };

  return (
    <ActionDialog
      open
      onClose={onClose}
      title={party ? msg("party.edit", { name: party.name }) : msg(`${side.key}.newParty`)}
      submitLabel={msg(`${side.key}.saveParty`)}
      action={save}
      refresh={[["ledger", side.key, "parties"]]}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!party && (
        <>
          <div className="grid grid-cols-2 gap-4">
            <Field label={msg("ledger.col.code")} required>
              <Input
                value={form.code}
                maxLength={20}
                onChange={(e) => set({ code: e.target.value.toUpperCase() })}
              />
            </Field>
            <Field label={msg("doc.currency")} required>
              <Select
                value={form.currencyCode || base}
                onChange={(e) => set({ currencyCode: e.target.value })}
              >
                {currencies.length === 0 && <option value="">{msg("common.loading")}</option>}
                {currencies
                  .filter((c) => c.isActive)
                  .map((c) => (
                    <option key={c.code} value={c.code}>
                      {c.code} {c.name}
                    </option>
                  ))}
              </Select>
            </Field>
          </div>
          <Field label={msg(`${side.key}.controlAccount`)} required hint={msg("party.fixedHint")}>
            <AccountSelect
              by="code"
              type={side.controlAccount}
              value={form.accountCode}
              onChange={(accountCode) => set({ accountCode })}
            />
          </Field>
        </>
      )}
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("party.termsDays")} required>
          <Input
            type="number"
            min={0}
            max={365}
            value={form.paymentTermsDays}
            onChange={(e) => set({ paymentTermsDays: e.target.value })}
          />
        </Field>
        {side.hasCreditLimit && (
          <Field label={msg("party.creditLimit")} hint={msg("party.limitHint")}>
            <AmountInput value={form.creditLimit} onChange={(e) => set({ creditLimit: e.target.value })} />
          </Field>
        )}
      </div>
      <Field label={msg("party.taxNumber")}>
        <Input value={form.taxNumber} maxLength={30} onChange={(e) => set({ taxNumber: e.target.value })} />
      </Field>
      <Field label={msg("org.email")} hint={msg("party.emailHint")}>
        <Input
          type="email"
          value={form.email}
          maxLength={200}
          onChange={(e) => set({ email: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}
