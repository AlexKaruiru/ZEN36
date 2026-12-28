"use client";

import { BankSelect } from "@/components/ledger/bank";
import { AccountSelect } from "@/components/ledger/pickers";
import { AmountInput, Field, Input, Select } from "@/components/ui";
import type { BankEntry, BankEntryKind, bankApi } from "@/lib/api/ledger/bank";
import { parseAmount, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** A bank entry while it is typed. */
export interface EntryDraft {
  kind: BankEntryKind;
  bankAccountCode: string;
  toBankAccountCode: string;
  counterAccountCode: string;
  entryDate: string;
  amount: string;
  description: string;
  reference: string;
}

export const blankEntry = (): EntryDraft => ({
  kind: "Payment",
  bankAccountCode: "",
  toBankAccountCode: "",
  counterAccountCode: "",
  entryDate: today(),
  amount: "",
  description: "",
  reference: "",
});

/** A saved one, to be corrected. */
export const entryDraft = (e: BankEntry): EntryDraft => ({
  kind: e.kind,
  bankAccountCode: e.bankAccountCode,
  toBankAccountCode: e.toBankAccountCode ?? "",
  counterAccountCode: e.toBankAccountCode ? "" : e.counterAccountCode,
  entryDate: e.entryDate,
  amount: String(e.amount),
  description: e.description,
  reference: e.reference ?? "",
});

export const entryRequest = (d: EntryDraft): Parameters<typeof bankApi.createEntry>[0] => ({
  kind: d.kind,
  bankAccountCode: d.bankAccountCode,
  // One of the two; the other can still hold what was chosen before the type changed.
  toBankAccountCode: d.kind === "Transfer" ? d.toBankAccountCode : null,
  counterAccountCode: d.kind === "Transfer" ? null : d.counterAccountCode,
  entryDate: d.entryDate,
  amount: parseAmount(d.amount),
  description: d.description.trim(),
  reference: d.reference.trim() || null,
});

interface EntryFieldsProps {
  value: EntryDraft;
  onChange: (patch: Partial<EntryDraft>) => void;
  /** From a statement line: its account, direction and amount are facts. */
  fromStatement?: boolean;
}

/** The fields of a bank entry, for its own screen and for booking a statement line. */
export function EntryFields({ value, onChange, fromStatement }: EntryFieldsProps) {
  const { kind } = value;
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      {!fromStatement && (
        <>
          <Field label={msg("ledger.col.type")} required>
            <Select value={kind} onChange={(e) => onChange({ kind: e.target.value as BankEntryKind })}>
              {(["Payment", "Receipt", "Transfer"] as const).map((k) => (
                <option key={k} value={k}>
                  {msg(`bank.kind.${k}`)}
                </option>
              ))}
            </Select>
          </Field>
          <Field label={msg("ledger.journal.date")} required>
            <Input
              type="date"
              value={value.entryDate}
              onChange={(e) => onChange({ entryDate: e.target.value })}
            />
          </Field>
          <Field label={msg(kind === "Receipt" ? "bank.into" : "bank.from")} required>
            <BankSelect
              value={value.bankAccountCode}
              onChange={(bankAccountCode) =>
                onChange({
                  bankAccountCode,
                  ...(bankAccountCode === value.toBankAccountCode && { toBankAccountCode: "" }),
                })
              }
            />
          </Field>
        </>
      )}
      {kind === "Transfer" ? (
        <Field label={msg("bank.into")} required>
          <BankSelect
            except={value.bankAccountCode}
            value={value.toBankAccountCode}
            onChange={(toBankAccountCode) => onChange({ toBankAccountCode })}
          />
        </Field>
      ) : (
        <Field
          label={msg(kind === "Receipt" ? "bank.source" : "bank.purpose")}
          required
          className={fromStatement ? "sm:col-span-2" : undefined}
        >
          <AccountSelect
            by="code"
            value={value.counterAccountCode}
            onChange={(counterAccountCode) => onChange({ counterAccountCode })}
          />
        </Field>
      )}
      {!fromStatement && (
        <Field label={msg("doc.amount")} required>
          <AmountInput value={value.amount} onChange={(e) => onChange({ amount: e.target.value })} />
        </Field>
      )}
      <Field label={msg("ledger.journal.reference")}>
        <Input
          value={value.reference}
          maxLength={50}
          onChange={(e) => onChange({ reference: e.target.value })}
        />
      </Field>
      <Field
        label={msg("ledger.journal.description")}
        required
        className={fromStatement ? undefined : "sm:col-span-2"}
      >
        <Input
          value={value.description}
          maxLength={200}
          onChange={(e) => onChange({ description: e.target.value })}
        />
      </Field>
    </div>
  );
}
