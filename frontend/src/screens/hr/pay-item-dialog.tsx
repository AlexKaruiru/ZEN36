"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { Checkbox, Field, Input, Select, toast } from "@/components/ui";
import {
  type PayBasis,
  type PayItem,
  type PayItemKind,
  type PayMethod,
  type PayrollTax,
  payrollApi,
} from "@/lib/api/hr/payroll";
import { msg } from "@/lib/i18n/msg";
import { accountsOf, PayAccountSelect, refresh } from "./shared";

const kinds: PayItemKind[] = ["Earning", "Deduction", "EmployerCost"];

/** How a kind may be worked out, and from what (the backend checks the same). */
const methodsOf = (kind: PayItemKind): PayMethod[] =>
  kind === "Earning" ? ["Fixed", "Percent"] : ["Fixed", "Percent", "Bands", "Flat"];
const basesOf = (kind: PayItemKind, beforeTax: boolean): PayBasis[] =>
  kind === "Earning" ? ["Basic"] : beforeTax ? ["Basic", "Gross"] : ["Basic", "Gross", "Taxable"];

/** The returns an item can go on (the backend checks the same). */
export const taxesOf = (kind: PayItemKind, method: PayMethod): PayrollTax[] => {
  if (kind === "Earning") return [];
  if (kind === "EmployerCost") return ["Pension", "HousingLevy", "TrainingLevy"];
  return [...(method === "Bands" ? (["IncomeTax"] as const) : []), "Pension", "Health", "HousingLevy"];
};

/** Leave `item` out to add a new one. How an existing one is worked out no longer changes. */
export function PayItemDialog({
  item,
  onClose,
  onSaved,
}: {
  item?: PayItem;
  onClose: () => void;
  onSaved?: (saved: PayItem) => void;
}) {
  const [form, setForm] = useState({
    code: "",
    name: item?.name ?? "",
    kind: item?.kind ?? ("Earning" as PayItemKind),
    method: item?.method ?? ("Fixed" as PayMethod),
    basis: item?.basis ?? ("Basic" as PayBasis),
    taxable: true,
    beforeTax: false,
    everyone: false,
    byDaysPaid: item?.byDaysPaid ?? false,
    tax: item?.tax ?? ("" as PayrollTax | ""),
    sequence: item?.sequence.toString() ?? "1",
    expense: item?.expenseAccountCode ?? "",
    liability: item?.liabilityAccountCode ?? "",
  });
  const set = (patch: Partial<typeof form>) =>
    setForm((f) => {
      const next = { ...f, ...patch };
      if (!methodsOf(next.kind).includes(next.method)) next.method = "Fixed";
      if (next.kind !== "Deduction") next.beforeTax = false;
      if (next.method === "Fixed") Object.assign(next, { basis: "Basic", everyone: false });
      if (next.method === "Flat") next.basis = "Gross"; // nothing paid, nothing owed
      if (next.tax && !taxesOf(next.kind, next.method).includes(next.tax)) next.tax = "";
      if (!basesOf(next.kind, next.beforeTax).includes(next.basis)) next.basis = "Basic";
      if (next.kind !== "Earning" || next.method !== "Fixed") next.byDaysPaid = false;
      return next;
    });
  const needs = accountsOf(form.kind);
  const taxes = taxesOf(form.kind, form.method);
  const save = () => {
    const details = {
      name: form.name.trim(),
      sequence: Number(form.sequence),
      byDaysPaid: form.byDaysPaid,
      tax: form.tax || null,
      expenseAccountCode: needs.expense ? form.expense : null,
      liabilityAccountCode: needs.liability ? form.liability : null,
    };
    return item
      ? payrollApi.updatePayItem(item.code, details)
      : payrollApi.createPayItem({
          ...details,
          code: form.code.trim(),
          kind: form.kind,
          method: form.method,
          basis: form.basis,
          taxable: form.kind === "Earning" && form.taxable,
          reducesTaxable: form.beforeTax,
          appliesToAll: form.everyone,
        });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={item ? msg("party.edit", { name: item.name }) : msg("pay.item.new")}
      description={msg(item ? "hr.nextRun" : "pay.item.newBody")}
      submitLabel={msg("pay.item.save")}
      disabled={(needs.expense && !form.expense) || (needs.liability && !form.liability)}
      action={save}
      refresh={refresh}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required hint={msg("pay.item.nameHint")}>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!item && (
        <>
          <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
            <Input
              value={form.code}
              maxLength={20}
              onChange={(e) => set({ code: e.target.value.toUpperCase() })}
            />
          </Field>
          <Field label={msg("pay.kind")} required hint={msg(`pay.kindHint.${form.kind}`)}>
            <Select value={form.kind} onChange={(e) => set({ kind: e.target.value as PayItemKind })}>
              {kinds.map((k) => (
                <option key={k} value={k}>
                  {msg(`pay.kind.${k}`)}
                </option>
              ))}
            </Select>
          </Field>
          <Field label={msg("pay.how")} required hint={form.method !== "Fixed" && msg("pay.rateNext")}>
            <Select value={form.method} onChange={(e) => set({ method: e.target.value as PayMethod })}>
              {methodsOf(form.kind).map((m) => (
                <option key={m} value={m}>
                  {msg(`pay.method.${m}`)}
                </option>
              ))}
            </Select>
          </Field>
          {(form.method === "Percent" || form.method === "Bands") && (
            <Field label={msg("pay.basis")} required>
              <Select value={form.basis} onChange={(e) => set({ basis: e.target.value as PayBasis })}>
                {basesOf(form.kind, form.beforeTax).map((b) => (
                  <option key={b} value={b}>
                    {msg(`pay.basisOption.${b}`)}
                  </option>
                ))}
              </Select>
            </Field>
          )}
          {form.kind === "Earning" && (
            <Checkbox
              label={msg("pay.taxable")}
              checked={form.taxable}
              onCheckedChange={(on) => set({ taxable: on === true })}
            />
          )}
          {form.kind === "Deduction" && (
            <Checkbox
              label={msg("pay.beforeTax")}
              checked={form.beforeTax}
              onCheckedChange={(on) => set({ beforeTax: on === true })}
            />
          )}
          {form.method !== "Fixed" && (
            <Checkbox
              label={msg("pay.forEveryone")}
              checked={form.everyone}
              onCheckedChange={(on) => set({ everyone: on === true })}
            />
          )}
        </>
      )}
      {form.kind === "Earning" && form.method === "Fixed" && (
        <Checkbox
          label={msg("pay.byDaysPaid")}
          checked={form.byDaysPaid}
          onCheckedChange={(on) => set({ byDaysPaid: on === true })}
        />
      )}
      {taxes.length > 0 && (
        <Field label={msg("pay.forTax")} hint={msg("pay.forTaxHint")}>
          <Select value={form.tax} onChange={(e) => set({ tax: e.target.value as PayrollTax | "" })}>
            <option value="">{msg("pay.forTax.none")}</option>
            {taxes.map((t) => (
              <option key={t} value={t}>
                {msg(`pay.forTax.${t}`)}
              </option>
            ))}
          </Select>
        </Field>
      )}
      {needs.expense && (
        <Field label={msg("pay.expenseAccount")} required hint={msg("pay.expenseHint")}>
          <PayAccountSelect
            type={["Expense"]}
            value={form.expense}
            onChange={(expense) => set({ expense })}
          />
        </Field>
      )}
      {needs.liability && (
        <Field label={msg("pay.liabilityAccount")} required hint={msg("pay.liabilityHint")}>
          <PayAccountSelect
            type={["Liability"]}
            value={form.liability}
            onChange={(liability) => set({ liability })}
          />
        </Field>
      )}
      <Field label={msg("pay.order")} required hint={msg("pay.orderHint")} className="max-w-40">
        <Input
          type="number"
          min={0}
          max={9999}
          value={form.sequence}
          onChange={(e) => set({ sequence: e.target.value })}
        />
      </Field>
    </ActionDialog>
  );
}
