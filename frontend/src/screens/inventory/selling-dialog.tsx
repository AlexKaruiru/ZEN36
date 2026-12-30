"use client";

import { useQuery } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { useItemGroups } from "@/components/inventory/pickers";
import { RemoveLine } from "@/components/line-buttons";
import { AmountInput, Button, Field, Input, Select, Textarea, toast } from "@/components/ui";
import { type Item, stockApi } from "@/lib/api/inventory/stock";
import { parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

interface PackForm {
  key: number;
  name: string;
  quantity: string;
  price: string;
  barcodes: string;
}

const codesIn = (text: string) => text.split(/[\s,;]+/).filter(Boolean);
const amount = (text: string) => (text.trim() ? parseAmount(text) : null);

/** Group, price, tax, barcodes and packs of an item. */
export function SellingDialog({ item, onClose }: { item: Item; onClose: () => void }) {
  const { data: groups = [] } = useItemGroups();
  const { data: taxCodes = [] } = useQuery({ queryKey: ["inv", "tax-codes"], queryFn: stockApi.taxCodes });
  const [form, setForm] = useState({
    groupCode: item.groupCode ?? "",
    price: item.price?.toFixed(2) ?? "",
    taxCode: item.taxCode ?? "",
    barcodes: item.barcodes.join("\n"),
  });
  const [packs, setPacks] = useState<PackForm[]>(() =>
    item.packs.map((p, key) => ({
      key,
      name: p.name,
      quantity: String(p.quantity),
      price: p.price?.toFixed(2) ?? "",
      barcodes: (p.barcodes ?? []).join("\n"),
    })),
  );
  const set = (patch: Partial<typeof form>) => setForm((f) => ({ ...f, ...patch }));
  const setPack = (key: number, patch: Partial<PackForm>) =>
    setPacks((all) => all.map((p) => (p.key === key ? { ...p, ...patch } : p)));
  const addPack = () =>
    setPacks((all) => [
      ...all,
      { key: (all.at(-1)?.key ?? 0) + 1, name: "", quantity: "", price: "", barcodes: "" },
    ]);
  const save = () =>
    stockApi.setSelling(item.code, {
      groupCode: form.groupCode || null,
      price: amount(form.price),
      taxCode: form.taxCode || null,
      barcodes: codesIn(form.barcodes),
      packs: packs.map((p) => ({
        name: p.name.trim(),
        quantity: parseAmount(p.quantity),
        price: amount(p.price),
        barcodes: codesIn(p.barcodes),
      })),
    });
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={msg("selling.of", { name: item.name })}
      submitLabel={msg("selling.save")}
      action={save}
      refresh={[["inv"], ["pos", "catalog"]]}
      onDone={() => toast.success(msg("party.saved", { name: item.name }))}
    >
      <Field label={msg("selling.group")}>
        <Select value={form.groupCode} onChange={(e) => set({ groupCode: e.target.value })}>
          <option value="">{msg("selling.noGroup")}</option>
          {groups
            .filter((g) => g.isActive || g.code === item.groupCode)
            .map((g) => (
              <option key={g.code} value={g.code}>
                {g.name}
              </option>
            ))}
        </Select>
      </Field>
      <div className="grid grid-cols-2 items-end gap-4">
        <Field label={msg("selling.priceOf", { unit: item.unit })}>
          <AmountInput value={form.price} onChange={(e) => set({ price: e.target.value })} />
        </Field>
        <Field label={msg("selling.tax")}>
          <Select value={form.taxCode} onChange={(e) => set({ taxCode: e.target.value })}>
            <option value="">{msg("till.noTax")}</option>
            {taxCodes.map((t) => (
              <option key={t.code} value={t.code}>
                {t.name}
              </option>
            ))}
            {item.taxCode && !taxCodes.some((t) => t.code === item.taxCode) && (
              <option value={item.taxCode}>{item.taxCode}</option>
            )}
          </Select>
        </Field>
      </div>
      <p className="text-muted text-sm">{msg("selling.priceHint")}</p>
      <Field label={msg("selling.barcodes")} hint={msg("selling.barcodesHint")}>
        <Textarea rows={2} value={form.barcodes} onChange={(e) => set({ barcodes: e.target.value })} />
      </Field>
      <div className="space-y-3">
        <div>
          <h3 className="font-medium text-sm">{msg("selling.packs")}</h3>
          <p className="text-muted text-sm">{msg("selling.packsHint")}</p>
        </div>
        {packs.map((p, i) => (
          <fieldset key={p.key} className="space-y-3 rounded-lg border border-line p-3">
            <legend className="sr-only">{msg("selling.pack", { number: i + 1 })}</legend>
            <div className="flex items-end gap-2">
              <Field label={msg("selling.packName")} required className="grow">
                <Input
                  value={p.name}
                  maxLength={20}
                  placeholder={msg("selling.packNameHint")}
                  onChange={(e) => setPack(p.key, { name: e.target.value })}
                />
              </Field>
              <RemoveLine
                line={i + 1}
                disabled={false}
                onClick={() => setPacks(packs.filter((x) => x.key !== p.key))}
              />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <Field label={`${msg("selling.packQuantity")} (${item.unit})`} required>
                <AmountInput
                  value={p.quantity}
                  onChange={(e) => setPack(p.key, { quantity: e.target.value })}
                />
              </Field>
              <Field label={msg("selling.packPrice")} hint={msg("selling.packPriceHint")}>
                <AmountInput value={p.price} onChange={(e) => setPack(p.key, { price: e.target.value })} />
              </Field>
            </div>
            <Field label={msg("selling.barcodes")}>
              <Textarea
                rows={1}
                value={p.barcodes}
                onChange={(e) => setPack(p.key, { barcodes: e.target.value })}
              />
            </Field>
          </fieldset>
        ))}
        {packs.length < 10 && (
          <Button variant="soft" size="sm" onClick={addPack}>
            <Plus aria-hidden />
            {msg("selling.addPack")}
          </Button>
        )}
      </div>
    </ActionDialog>
  );
}
