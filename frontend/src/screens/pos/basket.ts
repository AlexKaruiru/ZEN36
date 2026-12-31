import type { HeldLine, PaymentKind, TillCatalog } from "@/lib/api/pos/pos";
import { formatNumber, parseAmount } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { applyOffers, type LineOffer, runsAt } from "@/lib/offers/engine";

export type TillItem = TillCatalog["items"][number];

/** Quantity and price as typed. */
export interface BasketLine {
  item: TillItem;
  /** Name of the pack sold; null: units. Quantity and price are then of whole packs. */
  pack: string | null;
  quantity: string;
  price: string;
  /** "" = no tax. */
  taxCode: string;
}

/** The same item in units and in packs are two lines. */
export const lineKey = (line: Pick<BasketLine, "item" | "pack">) => `${line.item.code}|${line.pack ?? ""}`;

const packOf = ({ item, pack }: Pick<BasketLine, "item" | "pack">) => item.packs.find((p) => p.name === pack);

/** What it must cost; null: the cashier types a price. */
export const fixedPrice = (line: Pick<BasketLine, "item" | "pack">) =>
  line.pack === null ? line.item.price : (packOf(line)?.price ?? null);

/** Units of an item that leave the stock, over all its lines; a line without a usable quantity counts for none. */
export const unitsInBasket = (lines: BasketLine[], item: TillItem) =>
  lines
    .filter((l) => l.item.code === item.code)
    .reduce((sum, l) => sum + (parseAmount(l.quantity) || 0) * (packOf(l)?.quantity ?? 1), 0);

/** "Soda 500ml, Crate of 24" */
export function lineName(line: Pick<BasketLine, "item" | "pack">): string {
  const pack = packOf(line);
  if (!pack) return line.item.name;
  return `${line.item.name}, ${msg("selling.packOf", { name: pack.name, quantity: formatNumber(pack.quantity) })}`;
}

function newLine(item: TillItem, pack: string | null, quantity: string): BasketLine {
  const fixed = fixedPrice({ item, pack });
  const price = fixed ?? (pack === null ? item.lastPrice : null);
  const taxCode = fixed === null ? (item.taxCode ?? item.lastTaxCode) : item.taxCode;
  return { item, pack, quantity, price: price === null ? "" : price.toFixed(2), taxCode: taxCode ?? "" };
}

const decimals = (value: number, most: number) => Number(value.toFixed(most)) === value;
const cents = (value: number) => Math.round(Number((value * 100).toFixed(4))) / 100;

/** What the backend will make of the line; NaN until quantity and price are usable. */
export function lineTotal(line: BasketLine): number {
  const quantity = parseAmount(line.quantity);
  const price = parseAmount(line.price);
  return quantity > 0 && decimals(quantity, 4) && decimals(price, 2) ? cents(quantity * price) : Number.NaN;
}

const isIncomplete = (line: BasketLine) => Number.isNaN(lineTotal(line));

/** Whether the cashier sells at another price or tax than the fixed one: then no offer comes on top. */
const isChanged = (line: BasketLine) => {
  const fixed = fixedPrice(line);
  return (
    fixed !== null &&
    (parseAmount(line.price) !== fixed ||
      line.taxCode.toUpperCase() !== (line.item.taxCode ?? "").toUpperCase())
  );
};

/** The offer each line gets now, or null; a line that is not complete gets none yet. */
export function offersFor(
  lines: BasketLine[],
  { offers, utcOffset }: Pick<TillCatalog, "offers" | "utcOffset">,
  now = new Date(),
): (LineOffer | null)[] {
  const open = lines.filter((l) => !isIncomplete(l) && !isChanged(l));
  const applied = applyOffers(
    offers.filter((o) => runsAt(o, now, utcOffset)),
    open.map((l) => ({
      itemCode: l.item.code,
      groupCode: l.item.groupCode,
      quantity: parseAmount(l.quantity),
      unitPrice: parseAmount(l.price),
      isPack: l.pack !== null,
    })),
  );
  return lines.map((l) => applied[open.indexOf(l)] ?? null);
}

/** What offers take off in all. */
export const savedBy = (offers: (LineOffer | null)[]) =>
  cents(offers.reduce((sum, o) => sum + (o?.discount ?? 0), 0));

/** NaN as long as any line is incomplete. */
export const basketTotal = (lines: BasketLine[], offers: (LineOffer | null)[] = []) =>
  cents(lines.reduce((sum, l) => sum + lineTotal(l), 0) - savedBy(offers));

/** One more of it when it is in the basket already. */
export function addItem(lines: BasketLine[], item: TillItem, pack: string | null = null): BasketLine[] {
  const key = lineKey({ item, pack });
  if (lines.some((l) => lineKey(l) === key)) {
    return lines.map((l) =>
      lineKey(l) === key ? { ...l, quantity: String((parseAmount(l.quantity) || 0) + 1) } : l,
    );
  }
  return [...lines, newLine(item, pack, "1")];
}

/** The line sold as another pack, or in units; joined with the line that was so already. */
export function repack(lines: BasketLine[], line: BasketLine, pack: string | null): BasketLine[] {
  const other = lines.find((l) => lineKey(l) === lineKey({ item: line.item, pack }));
  if (!other) return lines.map((l) => (l === line ? newLine(line.item, pack, line.quantity) : l));
  const quantity = String((parseAmount(other.quantity) || 0) + (parseAmount(line.quantity) || 0));
  return lines.filter((l) => l !== line).map((l) => (l === other ? { ...l, quantity } : l));
}

/** The basket as it is kept while it is set aside; every line must be complete. */
export const toHeld = (lines: BasketLine[]): HeldLine[] =>
  lines.map((l) => ({
    itemCode: l.item.code,
    pack: l.pack,
    quantity: parseAmount(l.quantity),
    unitPrice: parseAmount(l.price),
    taxCode: l.taxCode || null,
    priceChanged: isChanged(l),
  }));

/**
 * A held basket at today's prices; a price the cashier had chosen stays, if this cashier may do that.
 * missing: items or packs no longer sold here.
 */
export function recall(held: HeldLine[], items: TillItem[], mayChangePrices: boolean) {
  const lines: BasketLine[] = [];
  const missing: string[] = [];
  for (const h of held) {
    const item = items.find((i) => i.code === h.itemCode);
    const pack = h.pack ?? null;
    if (!item || (pack !== null && !item.packs.some((p) => p.name === pack))) {
      missing.push(pack === null ? h.itemCode : `${h.itemCode} ${pack}`);
      continue;
    }
    const line = newLine(item, pack, String(h.quantity));
    const keepsPrice = fixedPrice(line) === null || (h.priceChanged && mayChangePrices);
    lines.push(keepsPrice ? { ...line, price: h.unitPrice.toFixed(2), taxCode: h.taxCode ?? "" } : line);
  }
  return { lines, missing };
}

/** exact: the code itself, or a barcode. Only this may be sold on a scan: part of another item's name is not that item. */
export function findItems(
  items: TillItem[],
  search: string,
): { matches: TillItem[]; exact?: { item: TillItem; pack: string | null } } {
  const text = search.trim().toLowerCase();
  if (!text) return { matches: items };
  const is = (code: string) => code.toLowerCase() === text;
  const matches: TillItem[] = [];
  let exact: { item: TillItem; pack: string | null } | undefined;
  for (const item of items) {
    const pack = item.packs.find((p) => p.barcodes.some(is));
    if (pack) exact = { item, pack: pack.name };
    if (is(item.code) || item.barcodes.some(is)) exact = { item, pack: null };
    if (exact?.item === item || `${item.code} ${item.name}`.toLowerCase().includes(text)) matches.push(item);
  }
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
