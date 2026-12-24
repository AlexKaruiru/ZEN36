"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { AmountInput, Field, Input, Select, toast } from "@/components/ui";
import { type AssetCategory, assetsApi, type DepreciationMethod } from "@/lib/api/fa/assets";
import type { AccountType } from "@/lib/api/types";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AssetAccountSelect } from "./shared";

type AccountField =
  | "assetAccountCode"
  | "accumulatedDepreciationAccountCode"
  | "depreciationExpenseAccountCode"
  | "disposalAccountCode";

/** The four accounts, and the types each may be (the backend checks the same). */
const accountFields: { field: AccountField; label: string; hint?: string; type: AccountType[] }[] = [
  { field: "assetAccountCode", label: msg("asset.costAccount"), type: ["Asset"] },
  {
    field: "accumulatedDepreciationAccountCode",
    label: msg("asset.accumulatedAccount"),
    hint: msg("asset.accumulatedAccountHint"),
    type: ["Asset"],
  },
  { field: "depreciationExpenseAccountCode", label: msg("asset.expenseAccount"), type: ["Expense"] },
  {
    field: "disposalAccountCode",
    label: msg("asset.disposalAccount"),
    hint: msg("asset.disposalAccountHint"),
    type: ["Income", "Expense"],
  },
];

/** Leave `category` out to add a new one. */
export function CategoryDialog({ category, onClose }: { category?: AssetCategory; onClose: () => void }) {
  const [form, setForm] = useState({
    code: "",
    name: category?.name ?? "",
    method: category?.method ?? ("StraightLine" as DepreciationMethod),
    life: category?.usefulLifeMonths?.toString() ?? "",
    rate: category?.annualRatePercent?.toString() ?? "",
    assetAccountCode: category?.assetAccountCode ?? "",
    accumulatedDepreciationAccountCode: category?.accumulatedDepreciationAccountCode ?? "",
    depreciationExpenseAccountCode: category?.depreciationExpenseAccountCode ?? "",
    disposalAccountCode: category?.disposalAccountCode ?? "",
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const straight = form.method === "StraightLine";
  const save = () => {
    const { code, name, life, rate, ...rest } = form;
    const details = {
      ...rest,
      name: name.trim(),
      usefulLifeMonths: straight ? Number(life) : null,
      annualRatePercent: straight ? null : parseAmount(rate),
    };
    return category
      ? assetsApi.updateCategory(category.code, details)
      : assetsApi.createCategory({ ...details, code: code.trim() });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={category ? msg("party.edit", { name: category.name }) : msg("asset.category.new")}
      description={category && msg("asset.category.editBody")}
      submitLabel={msg("asset.category.save")}
      disabled={accountFields.some((a) => !form[a.field])}
      action={save}
      refresh={[["fa"]]}
      onDone={(saved) => toast.success(msg("party.saved", { name: saved.name }))}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      {!category && (
        <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
          <Input
            value={form.code}
            maxLength={20}
            onChange={(e) => set({ code: e.target.value.toUpperCase() })}
          />
        </Field>
      )}
      <Field label={msg("asset.method")} required>
        <Select value={form.method} onChange={(e) => set({ method: e.target.value as DepreciationMethod })}>
          <option value="StraightLine">{msg("asset.straightLine")}</option>
          <option value="ReducingBalance">{msg("asset.reducingBalance")}</option>
        </Select>
      </Field>
      {straight ? (
        <Field label={msg("asset.life")} required hint={msg("asset.lifeHint")}>
          <Input
            type="number"
            min={1}
            max={1200}
            value={form.life}
            onChange={(e) => set({ life: e.target.value })}
          />
        </Field>
      ) : (
        <Field label={msg("asset.rate")} required hint={msg("asset.rateHint")}>
          <AmountInput value={form.rate} onChange={(e) => set({ rate: e.target.value })} />
        </Field>
      )}
      {accountFields.map(({ field, label, hint, type }) => (
        <Field key={field} label={label} required hint={hint}>
          <AssetAccountSelect type={type} value={form[field]} onChange={(code) => set({ [field]: code })} />
        </Field>
      ))}
    </ActionDialog>
  );
}
