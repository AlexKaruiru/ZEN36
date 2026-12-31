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
import { Checkbox } from "@/components/ui";
import { pricesApi, type SalePrices, type SalesQuote } from "@/lib/api/sales/quotes";
import type { SalesOrder } from "@/lib/api/sales/selling";
import { formatMoney, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { applyOffers } from "@/lib/offers/engine";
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
  | "offerName"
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

/** An offer on a line: its name, and what is paid for one, before tax. */
interface OfferPrice {
  name: string;
  unitPrice: number;
}

const priceOf = (l: DraftLine) =>
  afterDiscount(parseAmount(l.unitPrice) || 0, parseAmount(l.discount ?? "") || 0);

/**
 * The offers of the day by line key, for items at the price the customer normally pays. As the server does it: offers are with tax,
 * so what one takes off is turned into a lower price before tax.
 */
export function offersOn(
  lines: DraftLine[],
  prices: SalePrices | undefined,
  taxCodes: { code: string; rate: number }[],
): Map<number, OfferPrice> {
  const found = new Map<number, OfferPrice>();
  if (!prices?.offers.length) return found;
  const open = lines.flatMap((line) => {
    const { itemCode } = splitTarget(line.accountCode);
    const quantity = parseAmount(line.quantity) || 0;
    const list = listPrice(prices, itemCode, quantity);
    const price = priceOf(line);
    if (!itemCode || quantity <= 0 || list === undefined) return [];
    if (price !== afterDiscount(list, prices.discountPercent)) return [];
    const withTax = 1 + (taxCodes.find((t) => t.code === line.taxCode)?.rate ?? 0) / 100;
    return [{ key: line.key, itemCode, quantity, price, withTax }];
  });
  const offers = prices.offers.map((o) => ({ ...o, groups: [], from: null, to: null }));
  applyOffers(
    offers,
    open.map((l) => ({
      itemCode: l.itemCode,
      groupCode: null,
      quantity: l.quantity,
      unitPrice: l.price * l.withTax,
      isPack: false,
    })),
  ).forEach((got, i) => {
    const l = open[i];
    if (!got || !l) return;
    const unitPrice = Math.max(0, l.price - got.discount / l.quantity / l.withTax);
    found.set(l.key, { name: got.offer.name, unitPrice: Math.round(unitPrice * 1e6) / 1e6 });
  });
  return found;
}

/** What was quoted stays, for the same item, quantity and price. */
function asQuoted(lines: DraftLine[], saved: SavedLine[]): Map<number, OfferPrice> {
  const left = saved.filter((s) => s.offerName);
  const found = new Map<number, OfferPrice>();
  for (const l of lines) {
    const i = left.findIndex(
      (s) =>
        s.itemCode === splitTarget(l.accountCode).itemCode &&
        s.quantity === parseAmount(l.quantity) &&
        s.basePrice === parseAmount(l.unitPrice) &&
        s.discountPercent === (parseAmount(l.discount ?? "") || 0),
    );
    const [same] = i < 0 ? [] : left.splice(i, 1);
    if (same?.offerName) found.set(l.key, { name: same.offerName, unitPrice: same.unitPrice });
  }
  return found;
}

interface SaleLinesOf {
  /** Of the record that is corrected or made into an order. */
  saved?: SavedLine[];
  /** An order made from a quote: only the offers that were quoted. */
  quoted?: boolean;
  customerCode: string;
  /** Without a customer. */
  currencyCode?: string;
  date: string;
}

/** The lines of a quote or order while they are entered, with prices from the price list. */
export function useSaleLines({ saved, quoted, customerCode, currencyCode, date }: SaleLinesOf) {
  const [typed, setTyped] = useState<SaleLine[]>(() => (saved ? draftsOf(saved) : [emptyLine()]));
  const [itemAccountCode, setItemAccountCode] = useState(() => accountOf(saved));
  const [withOffers, setWithOffers] = useState(() => !saved || saved.some((l) => l.offerName));
  const taxCodes = useChoices().data?.taxCodes ?? [];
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
  const hasOffers = quoted ? Boolean(saved?.some((l) => l.offerName)) : Boolean(prices?.offers.length);
  const offers =
    withOffers && hasOffers
      ? quoted
        ? asQuoted(lines, saved ?? [])
        : offersOn(lines, prices, taxCodes)
      : new Map<number, OfferPrice>();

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
    hasOffers,
    withOffers: withOffers && hasOffers,
    setWithOffers,
    offers,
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
  const itemOf = (target: string) => choices?.items.find((i) => i.code === splitTarget(target).itemCode);
  const itemName = (target: string) => itemOf(target)?.name ?? "";
  /** The tax the item is normally sold with, while that can still be used. */
  const itemTax = (target: string) => choices?.taxCodes.find((t) => t.code === itemOf(target)?.taxCode)?.code;
  const { prices } = of;
  const usual = (line: DraftLine) => {
    const { itemCode } = splitTarget(line.accountCode);
    const offer = of.offers.get(line.key);
    if (offer) return msg("price.offer", { name: offer.name, price: formatMoney(offer.unitPrice) });
    const list = listPrice(prices, itemCode, parseAmount(line.quantity) || 0);
    if (list === undefined || !line.unitPrice) return undefined;
    const agreed = afterDiscount(list, prices?.discountPercent ?? 0);
    return priceOf(line) < agreed ? msg("price.belowUsual", { price: formatMoney(agreed) }) : undefined;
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
      {of.hasOffers && (
        <Checkbox
          label={msg("price.takeOffers")}
          checked={of.withOffers}
          onCheckedChange={(on) => {
            of.setWithOffers(on === true);
            onChange();
          }}
        />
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
        reduced={(line) => of.offers.get(line.key)?.unitPrice}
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
                  taxCode: itemTax(accountCode) ?? line.taxCode,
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
