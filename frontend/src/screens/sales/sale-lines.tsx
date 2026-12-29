"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { ItemOrAccountPicker, splitTarget, targetOf } from "@/components/inventory/pickers";
import {
  afterDiscount,
  DocumentLines,
  type DraftLine,
  draftLines,
  emptyLine,
} from "@/components/ledger/document-lines";
import { pricesApi, type SalePrices, type SalesQuote } from "@/lib/api/sales/quotes";
import type { SalesOrder } from "@/lib/api/sales/selling";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { useChoices } from "./pickers";

/** What was typed stays; the rest follows the item, the quantity, the customer and the day. */
interface SaleLine extends DraftLine {
  ownPrice?: boolean;
  ownDiscount?: boolean;
}
type SavedLine = Pick<
  (SalesOrder | SalesQuote)["lines"][number],
  | "itemCode"
  | "incomeAccountCode"
  | "description"
  | "quantity"
  | "basePrice"
  | "unitPrice"
  | "discountPercent"
  | "taxCode"
>;

/** The form has one income account for all stock lines. */
const accountOf = (saved: SavedLine[] = []) => saved.find((l) => l.itemCode)?.incomeAccountCode ?? "";
const draftsOf = (saved: SavedLine[]): SaleLine[] =>
  draftLines(saved, (l) => targetOf(l.itemCode, l.incomeAccountCode)).map((l, i) => ({
    ...l,
    unitPrice: String(saved[i]?.basePrice ?? ""),
    discount: saved[i]?.discountPercent ? String(saved[i].discountPercent) : "",
    ownPrice: true,
    ownDiscount: true,
  }));

/** The price kept for this many of an item, before the customer's discount. */
export function listPrice(prices: SalePrices | undefined, itemCode: string | null, quantity: number) {
  const steps = prices?.prices.filter((p) => p.itemCode === itemCode && p.minQuantity <= quantity) ?? [];
  return steps.reduce<(typeof steps)[number] | null>(
    (best, p) => (best && best.minQuantity > p.minQuantity ? best : p),
    null,
  )?.unitPrice;
}

/** Fills in what the user did not type. */
export function withPrices(lines: SaleLine[], prices: SalePrices | undefined): SaleLine[] {
  return lines.map((l) => ({
    ...l,
    unitPrice: l.ownPrice
      ? l.unitPrice
      : String(listPrice(prices, splitTarget(l.accountCode).itemCode, parseAmount(l.quantity) || 0) ?? ""),
    discount: l.ownDiscount ? l.discount : prices?.discountPercent ? String(prices.discountPercent) : "",
  }));
}

interface SaleLinesOf {
  /** Of the record that is corrected or made into an order. */
  saved?: SavedLine[];
  customerCode: string;
  /** Without a customer. */
  currencyCode?: string;
  date: string;
}

/** The lines of a quote or order while they are entered, with prices from the price list. */
export function useSaleLines({ saved, customerCode, currencyCode, date }: SaleLinesOf) {
  const [typed, setTyped] = useState<SaleLine[]>(() => (saved ? draftsOf(saved) : [emptyLine()]));
  const [itemAccountCode, setItemAccountCode] = useState(() => accountOf(saved));
  const { data: prices } = useQuery({
    queryKey: ["sales", "prices", { customerCode, currencyCode, date }],
    queryFn: () =>
      pricesApi.propose({
        ...(customerCode ? { customerCode } : { currencyCode: currencyCode ?? "" }),
        date,
      }),
    enabled: Boolean((customerCode || currencyCode) && date),
  });
  const lines = withPrices(typed, prices);

  const change = (next: SaleLine[]) =>
    setTyped(
      next.map((l) => {
        const before = lines.find((b) => b.key === l.key);
        // A new line, or another item: what was typed for the old one does not count for it.
        if (!before || before.accountCode !== l.accountCode)
          return { ...l, ownPrice: !splitTarget(l.accountCode).itemCode && l.ownPrice };
        return {
          ...l,
          ownPrice: l.ownPrice || l.unitPrice !== before.unitPrice,
          ownDiscount: l.ownDiscount || l.discount !== before.discount,
        };
      }),
    );

  /** A record made otherwise can have an account per item: those stay, unless another one is chosen here. */
  const itemAccount = (itemCode: string) =>
    (itemAccountCode === accountOf(saved) &&
      saved?.find((l) => l.itemCode === itemCode)?.incomeAccountCode) ||
    itemAccountCode;

  return {
    lines,
    change,
    prices,
    itemAccountCode,
    setItemAccountCode,
    hasStock: lines.some((l) => splitTarget(l.accountCode).itemCode),
    reset: () => {
      setTyped([emptyLine()]);
      setItemAccountCode("");
    },
    request: () =>
      lines.map((l) => {
        const { itemCode, accountCode } = splitTarget(l.accountCode);
        return {
          itemCode,
          incomeAccountCode: accountCode ?? (itemCode ? itemAccount(itemCode) : ""),
          description: l.description,
          quantity: parseAmount(l.quantity),
          unitPrice: parseAmount(l.unitPrice),
          discountPercent: l.discount ? parseAmount(l.discount) : 0,
          taxCode: l.taxCode || null,
        };
      }),
  };
}

export function SaleLines({
  of,
  currency,
  onChange,
}: {
  of: ReturnType<typeof useSaleLines>;
  currency?: string;
  onChange: () => void;
}) {
  const { data: choices } = useChoices();
  const itemName = (target: string) =>
    choices?.items.find((i) => i.code === splitTarget(target).itemCode)?.name ?? "";
  const { prices } = of;
  const usual = (line: DraftLine) => {
    const { itemCode } = splitTarget(line.accountCode);
    const list = listPrice(prices, itemCode, parseAmount(line.quantity) || 0);
    if (list === undefined || !line.unitPrice) return undefined;
    const agreed = afterDiscount(list, prices?.discountPercent ?? 0);
    const now = afterDiscount(parseAmount(line.unitPrice) || 0, parseAmount(line.discount ?? "") || 0);
    return now < agreed ? msg("price.belowUsual", { price: formatMoney(agreed) }) : undefined;
  };
  return (
    <div className="space-y-3">
      {prices && (prices.priceListName || prices.discountPercent > 0) && (
        <p className="text-muted text-sm">
          {[
            prices.priceListName && msg("price.from", { name: prices.priceListName }),
            prices.discountPercent > 0 && msg("price.customerDiscount", { percent: prices.discountPercent }),
          ]
            .filter(Boolean)
            .join(" ")}
        </p>
      )}
      <DocumentLines
        lines={of.lines}
        onChange={(next) => {
          of.change(next);
          onChange();
        }}
        tax="output"
        discount
        taxCodes={choices?.taxCodes ?? []}
        priceHint={usual}
        currency={currency}
        target={{
          label: msg("stock.itemOrAccount"),
          render: (line, change) => (
            <ItemOrAccountPicker
              items={choices?.items}
              accounts={choices?.incomeAccounts ?? []}
              value={line.accountCode}
              onChange={(accountCode) =>
                change({
                  accountCode,
                  // The item's name, unless the user typed something of their own.
                  ...((!line.description || line.description === itemName(line.accountCode)) && {
                    description: itemName(accountCode),
                  }),
                })
              }
            />
          ),
        }}
      />
    </div>
  );
}
