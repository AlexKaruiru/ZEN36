"use client";

import { ItemSelect, useItems } from "@/components/inventory/pickers";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { AmountInput, Field } from "@/components/ui";
import type { StockKind } from "@/lib/api/inventory/stock";
import { formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** One line while it is typed. */
export interface StockLine {
  key: number;
  itemCode: string;
  quantity: string;
  unitCost: string;
}

export const emptyLine = (key = 1): StockLine => ({ key, itemCode: "", quantity: "", unitCost: "" });
export const nextKey = (lines: StockLine[]) => Math.max(0, ...lines.map((l) => l.key)) + 1;

/** A count gives a cost only for what was not there: the rest goes at the average. */
export const needsCost = (kind: StockKind, line: StockLine, onHand: number | undefined) =>
  kind === "Receipt" ||
  (kind === "Count" && line.itemCode !== "" && onHand === 0 && parseAmount(line.quantity) > 0);

interface StockLinesProps {
  kind: StockKind;
  lines: StockLine[];
  onChange: (lines: StockLine[]) => void;
  /** Of the chosen warehouse, by item; null while no warehouse is chosen. */
  onHand: ReadonlyMap<string, number> | null;
}

const grids: Record<StockKind, string> = {
  Receipt: "lg:grid-cols-[1fr_8rem_9rem_9rem_2.25rem]",
  Issue: "lg:grid-cols-[1fr_9rem_9rem_2.25rem]",
  Transfer: "lg:grid-cols-[1fr_9rem_9rem_2.25rem]",
  Count: "lg:grid-cols-[1fr_9rem_8rem_8rem_9rem_2.25rem]",
};

export function StockLines({ kind, lines, onChange, onHand }: StockLinesProps) {
  const { data: items = [] } = useItems();
  const units = new Map(items.map((i) => [i.code, i.unit]));
  const update = (key: number, patch: Partial<StockLine>) =>
    onChange(lines.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  const there = (l: StockLine) => (onHand && l.itemCode ? (onHand.get(l.itemCode) ?? 0) : undefined);
  const label = "lg:[&>label]:sr-only";
  const quantityLabel = msg(kind === "Count" ? "stock.counted" : "doc.quantity");
  const asksCost = lines.some((l) => needsCost(kind, l, there(l)));
  const heads = {
    Receipt: [quantityLabel, msg("stock.unitCost"), msg("stock.value")],
    Issue: [msg("stock.onHand"), quantityLabel],
    Transfer: [msg("stock.onHand"), quantityLabel],
    Count: [
      msg("stock.inSystem"),
      quantityLabel,
      msg("stock.difference"),
      asksCost ? msg("stock.unitCost") : "",
    ],
  }[kind];
  const total = lines.reduce(
    (sum, l) => sum + (parseAmount(l.quantity) || 0) * (parseAmount(l.unitCost) || 0),
    0,
  );

  return (
    <div>
      <div className={`mb-1.5 hidden gap-3 font-medium text-sm lg:grid ${grids[kind]}`} aria-hidden>
        <span>{msg("doc.line")}</span>
        {heads.map((h) => (
          <span key={h} className="text-right">
            {h}
          </span>
        ))}
      </div>
      <ul className="space-y-4 lg:space-y-2">
        {lines.map((line, i) => {
          const before = there(line);
          const typed = parseAmount(line.quantity);
          const short = (kind === "Issue" || kind === "Transfer") && before !== undefined && typed > before;
          const text = (value: string | undefined, name: string) => (
            <span className="self-center text-sm tabular-nums lg:pt-2 lg:text-right">
              <span className="mr-2 text-muted lg:sr-only">{name}</span>
              {value}
            </span>
          );
          const system = text(
            before === undefined ? undefined : `${formatNumber(before)} ${units.get(line.itemCode) ?? ""}`,
            heads[0] ?? "",
          );
          return (
            <li
              key={line.key}
              className={`grid grid-cols-2 items-start gap-3 border-line border-b pb-4 lg:border-0 lg:pb-0 ${grids[kind]}`}
            >
              <Field label={msg("doc.line")} required className={`col-span-2 lg:col-span-1 ${label}`}>
                <ItemSelect
                  value={line.itemCode}
                  onChange={(itemCode) => update(line.key, { itemCode })}
                  except={lines.filter((l) => l !== line).map((l) => l.itemCode)}
                />
              </Field>
              {kind !== "Receipt" && system}
              <Field
                label={quantityLabel}
                required
                error={short && msg("stock.short", { quantity: formatNumber(before ?? 0) })}
                className={label}
              >
                <AmountInput
                  value={line.quantity}
                  onChange={(e) => update(line.key, { quantity: e.target.value })}
                />
              </Field>
              {kind === "Count" &&
                text(
                  before === undefined || Number.isNaN(typed)
                    ? undefined
                    : `${typed > before ? "+" : ""}${formatNumber(Number((typed - before).toFixed(4)))}`,
                  msg("stock.difference"),
                )}
              {needsCost(kind, line, before) ? (
                <Field label={msg("stock.unitCost")} required className={label}>
                  <AmountInput
                    value={line.unitCost}
                    onChange={(e) => update(line.key, { unitCost: e.target.value })}
                  />
                </Field>
              ) : (
                kind === "Count" && <span className="max-lg:hidden" />
              )}
              {kind === "Receipt" &&
                text(
                  formatMoney((parseAmount(line.quantity) || 0) * (parseAmount(line.unitCost) || 0)),
                  msg("stock.value"),
                )}
              <RemoveLine
                line={i + 1}
                disabled={lines.length === 1}
                onClick={() => onChange(lines.filter((l) => l.key !== line.key))}
                className="col-start-2 justify-self-end lg:col-start-auto"
              />
            </li>
          );
        })}
      </ul>
      <div className="mt-4 flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <AddLine onClick={() => onChange([...lines, emptyLine(nextKey(lines))])} />
        {kind === "Receipt" && (
          <p className="font-semibold text-sm tabular-nums">
            {msg("ledger.col.total")} <span className="ml-6">{formatMoney(total)}</span>
          </p>
        )}
      </div>
    </div>
  );
}
