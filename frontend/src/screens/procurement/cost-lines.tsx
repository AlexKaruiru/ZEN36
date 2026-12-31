"use client";

import { AddLine, RemoveLine } from "@/components/line-buttons";
import { AmountInput, Field, Input, Select } from "@/components/ui";
import type { CostBasis } from "@/lib/api/procurement/purchasing";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const bases: CostBasis[] = ["Value", "Quantity", "Weight"];

export interface CostLine {
  key: number;
  description: string;
  amount: string;
  basis: CostBasis;
  /** Only for this item. */
  itemCode: string;
}

export const emptyCost = (key = 1): CostLine => ({
  key,
  description: "",
  amount: "",
  basis: "Value",
  itemCode: "",
});
/** Lines of what was saved before, such as the costs that were expected. */
export const costLines = (costs: { description: string; amount: number; basis: CostBasis }[]): CostLine[] =>
  costs.map((c, i) => ({ ...emptyCost(i + 1), ...c, amount: String(c.amount) }));
export const toCosts = (costs: CostLine[]) =>
  costs.map((c) => ({
    description: c.description.trim(),
    amount: parseAmount(c.amount) || 0,
    basis: c.basis,
  }));
export const costsComplete = (costs: CostLine[]) =>
  toCosts(costs).every((c) => c.description && c.amount > 0);

interface CostLinesProps {
  value: CostLine[];
  onChange: (next: CostLine[]) => void;
  /** Names by code, to give a cost to one item only. */
  items?: ReadonlyMap<string, string>;
  /** The last line can go too. */
  optional?: boolean;
}

/** Freight, duty and other costs, and what each is shared by. */
export function CostLines({ value, onChange, items, optional = false }: CostLinesProps) {
  const update = (key: number, patch: Partial<CostLine>) =>
    onChange(value.map((c) => (c.key === key ? { ...c, ...patch } : c)));
  return (
    <>
      <ul className="space-y-4">
        {value.map((cost, i) => (
          <li
            key={cost.key}
            className={`grid grid-cols-2 items-end gap-3 border-line border-b pb-4 ${items ? "lg:grid-cols-[2fr_9rem_10rem_1fr_2.25rem]" : "lg:grid-cols-[2fr_9rem_10rem_2.25rem]"}`}
          >
            <Field label={msg("landed.cost")} required className="col-span-2 lg:col-span-1">
              <Input
                value={cost.description}
                maxLength={200}
                placeholder={msg("landed.costHint")}
                onChange={(e) => update(cost.key, { description: e.target.value })}
              />
            </Field>
            <Field label={msg("doc.amount")} required>
              <AmountInput
                value={cost.amount}
                onChange={(e) => update(cost.key, { amount: e.target.value })}
              />
            </Field>
            <Field label={msg("landed.sharedBy")}>
              <Select
                value={cost.basis}
                onChange={(e) => update(cost.key, { basis: e.target.value as CostBasis })}
              >
                {bases.map((b) => (
                  <option key={b} value={b}>
                    {msg(`landed.basis.${b}`)}
                  </option>
                ))}
              </Select>
            </Field>
            {items && (
              <Field label={msg("landed.onlyFor")}>
                <Select
                  value={items.has(cost.itemCode) ? cost.itemCode : ""}
                  onChange={(e) => update(cost.key, { itemCode: e.target.value })}
                >
                  <option value="">{msg("landed.allItems")}</option>
                  {[...items].map(([code, name]) => (
                    <option key={code} value={code}>
                      {name}
                    </option>
                  ))}
                </Select>
              </Field>
            )}
            <RemoveLine
              line={i + 1}
              disabled={!optional && value.length === 1}
              onClick={() => onChange(value.filter((c) => c !== cost))}
              className="col-start-2 justify-self-end lg:col-start-auto"
            />
          </li>
        ))}
      </ul>
      <div className="mt-4 flex flex-wrap items-center justify-between gap-4">
        <AddLine onClick={() => onChange([...value, emptyCost((value.at(-1)?.key ?? 0) + 1)])} />
        <p className="font-semibold text-sm tabular-nums">
          {msg("ledger.col.total")}{" "}
          <span className="ml-6">{formatMoney(toCosts(value).reduce((sum, c) => sum + c.amount, 0))}</span>
        </p>
      </div>
      <p className="mt-2 text-muted text-sm">{msg("landed.taxHint")}</p>
    </>
  );
}
