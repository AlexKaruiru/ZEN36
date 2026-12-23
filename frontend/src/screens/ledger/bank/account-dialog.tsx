"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AccountSelect } from "@/components/ledger/pickers";
import { Field, Input, toast } from "@/components/ui";
import { type BankAccount, bankApi } from "@/lib/api/ledger/bank";
import { msg } from "@/lib/i18n/msg";

interface BankAccountDialogProps {
  /** Leave out to add a new one. */
  account?: BankAccount;
  onClose: () => void;
  onSaved?: (account: BankAccount) => void;
}

/** Adds a bank or cash account, or changes one. Its code and ledger account never change: postings depend on them. */
export function BankAccountDialog({ account, onClose, onSaved }: BankAccountDialogProps) {
  const [form, setForm] = useState({
    code: "",
    name: account?.name ?? "",
    bankName: account?.bankName ?? "",
    last4: account?.accountNumberLast4 ?? "",
    glAccountCode: "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = () => {
    const details = {
      name: form.name.trim(),
      bankName: form.bankName.trim() || null,
      accountNumberLast4: form.last4 || null,
    };
    if (account) return bankApi.updateAccount(account.code, details);
    return bankApi.createAccount({
      ...details,
      code: form.code.trim(),
      glAccountCode: form.glAccountCode,
    });
  };

  return (
    <ActionDialog
      open
      onClose={onClose}
      title={account ? msg("party.edit", { name: account.name }) : msg("bank.newAccount")}
      submitLabel={msg("bank.saveAccount")}
      action={save}
      refresh={[["ledger", "bank", "accounts"]]}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!account && (
        <>
          <Field label={msg("ledger.col.code")} required>
            <Input
              value={form.code}
              maxLength={20}
              onChange={(e) => set({ code: e.target.value.toUpperCase() })}
            />
          </Field>
          <Field label={msg("bank.glAccount")} required hint={msg("bank.fixedHint")}>
            <AccountSelect
              by="code"
              type="Asset"
              value={form.glAccountCode}
              onChange={(glAccountCode) => set({ glAccountCode })}
            />
          </Field>
        </>
      )}
      <div className="grid grid-cols-2 gap-4">
        <Field label={msg("bank.bankName")} hint={msg("bank.cashHint")}>
          <Input value={form.bankName} maxLength={100} onChange={(e) => set({ bankName: e.target.value })} />
        </Field>
        <Field label={msg("bank.last4")} hint={msg("bank.last4Hint")}>
          <Input
            value={form.last4}
            inputMode="numeric"
            autoComplete="off"
            pattern="[0-9]{4}"
            maxLength={4}
            title={msg("bank.last4Hint")}
            onChange={(e) => set({ last4: e.target.value.replace(/\D/g, "") })}
          />
        </Field>
      </div>
    </ActionDialog>
  );
}
