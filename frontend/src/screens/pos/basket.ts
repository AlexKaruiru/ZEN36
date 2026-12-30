import type { PaymentKind, TillCatalog } from "@/lib/api/pos/pos";
import { parseAmount } from "@/lib/format";

export type TillItem = TillCatalog["items"][number];

/** Quantity and price as typed. */
export interface BasketLine {
  item: TillItem;
  quantity: string;
  price: string;
  /** "" = no tax. */
  taxCode: string;
}

const decimals = (value: number, most: number) => Number(value.toFixed(most)) === value;
const cents = (value: number) => Math.round(Number((value * 100).toFixed(4))) / 100;

/** What the backend will make of the line; NaN until quantity and price are usable. */
export function lineTotal(line: BasketLine): number {
  const quantity = parseAmount(line.quantity);
  const price = parseAmount(line.price);
  return quantity > 0 && decimals(quantity, 4) && decimals(price, 2) ? cents(quantity * price) : Number.NaN;
}

/** NaN as long as any line is incomplete. */
export const basketTotal = (lines: BasketLine[]) => cents(lines.reduce((sum, l) => sum + lineTotal(l), 0));

/** One more of it when it is in the basket already. */
export function addItem(lines: BasketLine[], item: TillItem): BasketLine[] {
  if (lines.some((l) => l.item.code === item.code)) {
    return lines.map((l) =>
      l.item.code === item.code ? { ...l, quantity: String((parseAmount(l.quantity) || 0) + 1) } : l,
    );
  }
  const price = item.lastPrice === null ? "" : item.lastPrice.toFixed(2);
  return [...lines, { item, quantity: "1", price, taxCode: item.lastTaxCode ?? "" }];
}

/** exact: the code itself. Only this may be sold on a scan: part of another item's name is not that item. */
export function findItems(items: TillItem[], search: string): { matches: TillItem[]; exact?: TillItem } {
  const text = search.trim().toLowerCase();
  if (!text) return { matches: items };
  const matches = items.filter((i) => `${i.code} ${i.name}`.toLowerCase().includes(text));
  const exact = matches.find((i) => i.code.toLowerCase() === text);
  return { matches, exact };
}

/** A scanner types faster than any person. milliseconds: from the first character to Enter. */
export const isScan = (text: string, milliseconds: number) =>
  text.length >= 4 && milliseconds / text.length < 50;

export interface Payment {
  methodCode: string;
  /** As typed. */
  amount: string;
  reference: string;
}

/** Change comes out of the drawer, so it can never be more than the cash that was handed over. */
export function settle(total: number, payments: { kind?: PaymentKind; amount: number }[]) {
  const paid = cents(payments.reduce((sum, p) => sum + (p.amount || 0), 0));
  const cash = cents(payments.filter((p) => p.kind === "Cash").reduce((sum, p) => sum + (p.amount || 0), 0));
  const change = Math.max(0, cents(paid - total));
  return { paid, change, missing: Math.max(0, cents(total - paid)), changeWithoutCash: change > cash };
}

/** Notes a customer is likely to hand over for the amount. */
export const likelyNotes = (total: number): number[] =>
  [...new Set([50, 100, 200, 500, 1000].map((note) => Math.ceil(total / note) * note))]
    .filter((n) => n > total)
    .sort((a, b) => a - b)
    .slice(0, 3);

/** The till's own id for a sale. crypto.randomUUID is missing on plain http, as on a shop's own network. */
export function newReference(): string {
  const random = crypto.getRandomValues(new Uint32Array(3));
  return `web-${Date.now().toString(36)}-${[...random].map((n) => n.toString(36)).join("")}`;
}
