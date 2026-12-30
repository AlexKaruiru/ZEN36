"use client";

import { BatchLines } from "@/components/inventory/batch-lines";
import { ItemSelect, useBatches, useItems } from "@/components/inventory/pickers";
import { AddLine, RemoveLine } from "@/components/line-buttons";
import { AmountInput, Button, Field } from "@/components/ui";
import type { Item, StockKind } from "@/lib/api/inventory/stock";
import { type BatchLine, emptyBatch, toBatches, together } from "@/lib/batches";
import { formatMoney, formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** One line while it is typed. */
export interface StockLine {
  key: number;
  itemCode: string;
  quantity: string;
  unitCost: string;
  /** Only for items kept in batches. */
  batches: BatchLine[];
}

export const emptyLine = (key = 1): StockLine => ({
  key,
  itemCode: "",
  quantity: "",
  unitCost: "",
  batches: [],
});
export const nextKey = (lines: StockLine[]) => Math.max(0, ...lines.map((l) => l.key)) + 1;

/** A count gives a cost only for what was not there: the rest goes at the average. */
export const needsCost = (kind: StockKind, line: StockLine, onHand: number | undefined) =>
  kind === "Receipt" ||
  (kind === "Count" && line.itemCode !== "" && onHand === 0 && parseAmount(line.quantity) > 0);

/** Of a receipt, a batch without a quantity is the rest of the line. */
export const batchesOf = (kind: StockKind, line: StockLine) =>
  toBatches(line.batches, kind === "Receipt" ? parseAmount(line.quantity) || 0 : undefined);

interface StockLinesProps {
  kind: StockKind;
  lines: StockLine[];
  onChange: (lines: StockLine[]) => void;
  /** Of the chosen warehouse, by item; null while no warehouse is chosen. */
  onHand: ReadonlyMap<string, number> | null;
  warehouseCode: string;
}

const grids: Record<StockKind, string> = {
  Receipt: "lg:grid-cols-[1fr_8rem_9rem_9rem_2.25rem]",
  Issue: "lg:grid-cols-[1fr_9rem_9rem_2.25rem]",
  Transfer: "lg:grid-cols-[1fr_9rem_9rem_2.25rem]",
  Count: "lg:grid-cols-[1fr_9rem_8rem_8rem_9rem_2.25rem]",
};

export function StockLines({ kind, lines, onChange, onHand, warehouseCode }: StockLinesProps) {
  const { data: items = [] } = useItems();
  const byCode = new Map(items.map((i) => [i.code, i]));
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
          const item = byCode.get(line.itemCode);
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
            before === undefined
              ? undefined
              : `${formatNumber(before)} ${byCode.get(line.itemCode)?.unit ?? ""}`,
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
                  onChange={(itemCode) =>
                    update(line.key, {
                      itemCode,
                      batches:
                        kind === "Receipt" && byCode.get(itemCode)?.tracksBatches ? [emptyBatch()] : [],
                    })
                  }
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
              {item?.tracksBatches && (
                <div className="col-span-full">
                  <LineBatches
                    kind={kind}
                    line={line}
                    item={item}
                    warehouseCode={warehouseCode}
                    onChange={(patch) => update(line.key, patch)}
                  />
                </div>
              )}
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

/** A receipt names its batches; a count lists them all; an issue or a transfer may leave the choice to the system. */
function LineBatches({
  kind,
  line,
  item,
  warehouseCode,
  onChange,
}: {
  kind: StockKind;
  line: StockLine;
  item: Item;
  warehouseCode: string;
  onChange: (patch: Partial<StockLine>) => void;
}) {
  const isReceipt = kind === "Receipt";
  const isCount = kind === "Count";
  const { data: held } = useBatches(
    { itemCode: item.code, warehouseCode },
    !isReceipt && warehouseCode !== "",
  );
  if (isReceipt) {
    return (
      <BatchLines
        name={item.name}
        value={line.batches}
        onChange={(batches) => onChange({ batches })}
        total={parseAmount(line.quantity) || 0}
      />
    );
  }
  if (line.batches.length === 0) {
    const known = held?.map((b, i) => ({
      ...emptyBatch(i + 1),
      batch: b.batch,
      expiryDate: b.expiryDate ?? "",
      held: b.quantity,
    }));
    return (
      <p className="flex flex-wrap items-center gap-3 text-muted text-sm">
        {msg(isCount ? "batch.countAll" : "batch.firstOut")}
        <Button
          variant="ghost"
          size="sm"
          disabled={!known || (!isCount && known.length === 0)}
          onClick={() => known && onChange({ batches: known.length > 0 ? known : [emptyBatch()] })}
        >
          {msg(isCount ? "batch.list" : "batch.choose")}
        </Button>
      </p>
    );
  }
  return (
    <div>
      <BatchLines
        name={item.name}
        value={line.batches}
        // What the batches are together is the quantity of the line.
        onChange={(batches) => onChange({ batches, quantity: String(together(batches)) })}
        canAdd={isCount}
      />
      {!isCount && (
        <Button variant="ghost" size="sm" onClick={() => onChange({ batches: [] })}>
          {msg("batch.auto")}
        </Button>
      )}
    </div>
  );
}
