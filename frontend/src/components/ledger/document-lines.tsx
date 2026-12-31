"use client";

import { Plus, Trash2 } from "lucide-react";
import type { ReactNode } from "react";
import { AmountInput, Button, Field, Input, Select } from "@/components/ui";
import type { AccountType, TaxCode } from "@/lib/api/types";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { AccountSelect, useTaxCodes } from "./pickers";

/** One line while it is typed. */
export interface DraftLine {
  key: number;
  description: string;
  /** Or what `target` puts here. */
  accountCode: string;
  quantity: string;
  unitPrice: string;
  taxCode: string;
  /** Percent off the unit price; only with `discount`. */
  discount?: string;
}

export const emptyLine = (key = 1): DraftLine => ({
  key,
  description: "",
  accountCode: "",
  quantity: "1",
  unitPrice: "",
  taxCode: "",
});

/** Saved lines, to be corrected. `target`: what stands in `accountCode` (see there). */
export const draftLines = <L extends Pick<DraftLine, "description"> & SavedLine>(
  lines: L[],
  target: (line: L) => string,
): DraftLine[] =>
  lines.map((l, i) => ({
    key: i + 1,
    description: l.description,
    accountCode: target(l),
    quantity: String(l.quantity),
    unitPrice: String(l.unitPrice),
    taxCode: l.taxCode ?? "",
  }));
interface SavedLine {
  quantity: number;
  unitPrice: number;
  taxCode: string | null;
}

const cents = (value: number) => Math.round((value + Number.EPSILON) * 100) / 100;

/** The unit price less a discount in percent, to 6 decimals as the backend keeps it. */
export const afterDiscount = (price: number, percent: number) =>
  Math.round(price * (100 - percent) * 1e4) / 1e6;

/** What the lines come to while typing. Only a help: the backend works out the amounts that count. */
export function estimate<L extends Pick<DraftLine, "quantity" | "unitPrice" | "taxCode" | "discount">>(
  lines: L[],
  taxCodes: Pick<TaxCode, "code" | "rate">[],
  reduced?: (line: L) => number | undefined,
) {
  const rates = new Map(taxCodes.map((t) => [t.code, t.rate]));
  let net = 0;
  let tax = 0;
  for (const l of lines) {
    const price =
      reduced?.(l) ?? afterDiscount(parseAmount(l.unitPrice) || 0, parseAmount(l.discount ?? "") || 0);
    const amount = cents((parseAmount(l.quantity) || 0) * price);
    net += amount;
    tax += cents((amount * (rates.get(l.taxCode) ?? 0)) / 100);
  }
  return { net: cents(net), tax: cents(tax), gross: cents(net + tax) };
}

interface DocumentLinesProps {
  lines: DraftLine[];
  onChange: (lines: DraftLine[]) => void;
  /** Income for invoices, Expense and Asset for bills. */
  accountType?: AccountType | AccountType[];
  /** Which side of the tax code applies. */
  tax: "output" | "input";
  currency?: string;
  /** Also asks a discount on each line. */
  discount?: boolean;
  /** Of a module whose users may not see the ledger; otherwise the ledger's own. */
  taxCodes?: Pick<TaxCode, "code" | "rate">[];
  /** A remark under the price of a line. */
  priceHint?: (line: DraftLine) => string | undefined;
  /** The unit price when it is lower than typed, for an offer; for the totals. */
  reduced?: (line: DraftLine) => number | undefined;
  /** Asks something else than an account, before the description: a stock item, say. */
  target?: {
    label: string;
    render: (line: DraftLine, change: (patch: Partial<DraftLine>) => void) => ReactNode;
  };
}

/** One row per line needs a wide window: the menu takes its part of it. */
const grids = {
  plain: "xl:grid-cols-[2fr_1.6fr_5rem_8rem_8rem_2.25rem]",
  discount: "xl:grid-cols-[2fr_1.6fr_5rem_8rem_5rem_8rem_2.25rem]",
};

/** The lines of an invoice, bill or order: what, which account, how many, price, tax; with totals. */
export function DocumentLines({
  lines,
  onChange,
  accountType,
  tax,
  currency,
  discount,
  priceHint,
  reduced,
  target,
  taxCodes: own,
}: DocumentLinesProps) {
  const grid = grids[discount ? "discount" : "plain"];
  const { data = [] } = useTaxCodes(!own);
  const usable = data.filter(
    (t) =>
      t.isActive && t.status === "Approved" && (tax === "output" ? t.outputAccountCode : t.inputAccountCode),
  );
  const taxCodes = own ?? usable;
  const totals = estimate(lines, taxCodes, reduced);
  const update = (key: number, patch: Partial<DraftLine>) =>
    onChange(lines.map((l) => (l.key === key ? { ...l, ...patch } : l)));
  const add = () => {
    const last = lines.at(-1);
    // The next line is most often of the same kind.
    onChange([
      ...lines,
      {
        ...emptyLine(Math.max(...lines.map((l) => l.key)) + 1),
        accountCode: target ? "" : (last?.accountCode ?? ""),
        taxCode: last?.taxCode ?? "",
      },
    ]);
  };
  const label = "xl:[&>label]:sr-only";
  const nameLabel = msg(target ? "ledger.journal.description" : "doc.line");
  const targetLabel = target?.label ?? msg("ledger.col.account");

  return (
    <div>
      <div className={`mb-1.5 hidden gap-3 font-medium text-sm xl:grid ${grid}`} aria-hidden>
        {(target ? [targetLabel, nameLabel] : [nameLabel, targetLabel]).map((text) => (
          <span key={text}>{text}</span>
        ))}
        <span className="text-right">{msg("doc.quantity")}</span>
        <span className="text-right">{msg("doc.unitPrice")}</span>
        {discount && <span className="text-right">{msg("doc.discount")}</span>}
        <span>{msg("doc.tax")}</span>
      </div>
      <ul className="space-y-4 xl:space-y-2">
        {lines.map((line, i) => (
          <li
            key={line.key}
            className={`grid grid-cols-2 gap-3 border-line border-b pb-4 xl:border-0 xl:pb-0 ${grid}`}
          >
            {target && (
              <Field label={targetLabel} required className={`col-span-2 xl:col-span-1 ${label}`}>
                {target.render(line, (patch) => update(line.key, patch))}
              </Field>
            )}
            <Field label={nameLabel} required className={`col-span-2 xl:col-span-1 ${label}`}>
              <Input
                value={line.description}
                maxLength={200}
                onChange={(e) => update(line.key, { description: e.target.value })}
              />
            </Field>
            {!target && (
              <Field label={targetLabel} required className={`col-span-2 xl:col-span-1 ${label}`}>
                <AccountSelect
                  by="code"
                  type={accountType}
                  value={line.accountCode}
                  onChange={(accountCode) => update(line.key, { accountCode })}
                />
              </Field>
            )}
            <Field label={msg("doc.quantity")} required className={label}>
              <AmountInput
                value={line.quantity}
                onChange={(e) => update(line.key, { quantity: e.target.value })}
              />
            </Field>
            <Field label={msg("doc.unitPrice")} required hint={priceHint?.(line)} className={label}>
              <AmountInput
                value={line.unitPrice}
                onChange={(e) => update(line.key, { unitPrice: e.target.value })}
              />
            </Field>
            {discount && (
              <Field label={msg("doc.discount")} className={label}>
                <AmountInput
                  value={line.discount ?? ""}
                  onChange={(e) => update(line.key, { discount: e.target.value })}
                />
              </Field>
            )}
            <Field label={msg("doc.tax")} className={label}>
              <Select value={line.taxCode} onChange={(e) => update(line.key, { taxCode: e.target.value })}>
                <option value="">{msg("doc.noTax")}</option>
                {taxCodes.map((t) => (
                  <option key={t.code} value={t.code}>
                    {t.code} ({t.rate}%)
                  </option>
                ))}
              </Select>
            </Field>
            <Button
              variant="ghost"
              size="icon"
              className="justify-self-end self-end xl:self-start"
              aria-label={msg("ledger.journal.removeLine", { line: i + 1 })}
              disabled={lines.length === 1}
              onClick={() => onChange(lines.filter((l) => l.key !== line.key))}
            >
              <Trash2 />
            </Button>
          </li>
        ))}
      </ul>
      <div className="mt-4 flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <Button variant="soft" size="sm" onClick={add}>
          <Plus aria-hidden />
          {msg("ledger.journal.addLine")}
        </Button>
        <Totals {...totals} currency={currency} />
      </div>
    </div>
  );
}

export function Totals({
  net,
  tax,
  gross,
  currency,
}: {
  net: number;
  tax: number;
  gross: number;
  currency?: string;
}) {
  return (
    <dl className="grid grid-cols-[1fr_auto] gap-x-8 gap-y-1 text-sm sm:min-w-64">
      <dt className="text-muted">{msg("doc.net")}</dt>
      <dd className="text-right tabular-nums">{formatMoney(net)}</dd>
      <dt className="text-muted">{msg("doc.tax")}</dt>
      <dd className="text-right tabular-nums">{formatMoney(tax)}</dd>
      <dt className="border-line border-t pt-1 font-semibold">
        {msg("ledger.col.total")} {currency}
      </dt>
      <dd className="border-line border-t pt-1 text-right font-semibold tabular-nums">
        {formatMoney(gross)}
      </dd>
    </dl>
  );
}
