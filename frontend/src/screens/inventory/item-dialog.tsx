"use client";

import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { StockAccountSelect } from "@/components/inventory/pickers";
import { AmountInput, Checkbox, Field, Input, toast } from "@/components/ui";
import { type Item, stockApi } from "@/lib/api/inventory/stock";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface ItemDialogProps {
  /** Leave out to add a new one. */
  item?: Item;
  /** Its accounts, and whether it is kept in batches, cannot change while there is stock of it. */
  hasStock?: boolean;
  onClose: () => void;
  onSaved?: (item: Item) => void;
}

export function ItemDialog({ item, hasStock, onClose, onSaved }: ItemDialogProps) {
  const [form, setForm] = useState({
    code: "",
    name: item?.name ?? "",
    unit: item?.unit ?? "",
    reorderLevel: item?.reorderLevel?.toString() ?? "",
    weight: item?.weight?.toString() ?? "",
    inventoryAccountCode: item?.inventoryAccountCode ?? "",
    adjustmentAccountCode: item?.adjustmentAccountCode ?? "",
    tracksBatches: item?.tracksBatches ?? false,
  });
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const save = () => {
    const details = {
      name: form.name.trim(),
      unit: form.unit.trim(),
      reorderLevel: form.reorderLevel.trim() ? parseAmount(form.reorderLevel) : null,
      weight: form.weight.trim() ? parseAmount(form.weight) : null,
      inventoryAccountCode: form.inventoryAccountCode,
      adjustmentAccountCode: form.adjustmentAccountCode,
      tracksBatches: form.tracksBatches,
    };
    return item
      ? stockApi.updateItem(item.code, { ...details, isActive: item.isActive })
      : stockApi.createItem({ ...details, code: form.code.trim() });
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={item ? msg("party.edit", { name: item.name }) : msg("item.new")}
      submitLabel={msg("item.save")}
      action={save}
      refresh={[["inv"]]}
      onDone={(saved) => {
        toast.success(msg("party.saved", { name: saved.name }));
        onSaved?.(saved);
      }}
    >
      <Field label={msg("ledger.col.name")} required>
        <Input value={form.name} maxLength={200} onChange={(e) => set({ name: e.target.value })} />
      </Field>
      <div className="grid grid-cols-2 gap-4">
        {!item && (
          <Field label={msg("ledger.col.code")} required hint={msg("item.codeHint")}>
            <Input
              value={form.code}
              maxLength={30}
              onChange={(e) => set({ code: e.target.value.toUpperCase() })}
            />
          </Field>
        )}
        <Field label={msg("stock.unit")} required hint={msg("item.unitHint")}>
          <Input value={form.unit} maxLength={20} onChange={(e) => set({ unit: e.target.value })} />
        </Field>
        <Field label={msg("stock.reorderLevel")} hint={msg("item.reorderHint")}>
          <AmountInput value={form.reorderLevel} onChange={(e) => set({ reorderLevel: e.target.value })} />
        </Field>
        <Field label={msg("item.weight")} hint={msg("item.weightHint")}>
          <AmountInput value={form.weight} onChange={(e) => set({ weight: e.target.value })} />
        </Field>
      </div>
      {hasStock ? (
        <p className="text-muted text-sm">{msg("item.accountsFixed")}</p>
      ) : (
        <>
          <Field label={msg("item.inventoryAccount")} required>
            <StockAccountSelect
              type={["Asset"]}
              value={form.inventoryAccountCode}
              onChange={(inventoryAccountCode) => set({ inventoryAccountCode })}
            />
          </Field>
          <Field label={msg("item.adjustmentAccount")} required hint={msg("item.adjustmentHint")}>
            <StockAccountSelect
              type={["Expense", "Income"]}
              value={form.adjustmentAccountCode}
              onChange={(adjustmentAccountCode) => set({ adjustmentAccountCode })}
            />
          </Field>
          <div>
            <Checkbox
              label={msg("batch.track")}
              checked={form.tracksBatches}
              onCheckedChange={(checked) => set({ tracksBatches: checked === true })}
            />
            <p className="mt-1 text-muted text-xs">{msg("batch.trackHint")}</p>
          </div>
        </>
      )}
    </ActionDialog>
  );
}
