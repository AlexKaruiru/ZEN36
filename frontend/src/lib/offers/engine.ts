import type { components } from "@/lib/api/schema";

/** An offer as Inventory keeps it for the till. */
export type RunningOffer = components["schemas"]["TillOfferDto"];

export interface OfferLine {
  itemCode: string;
  groupCode: string | null;
  quantity: number;
  /** Money is with tax. */
  unitPrice: number;
  /** Packs have a price of their own: only a percentage comes off. */
  isPack: boolean;
}

export interface LineOffer {
  offer: RunningOffer;
  discount: number;
}

/** A line of more units is a wholesale order, not a set of offers. */
const maxUnits = 10_000;

// Whole numbers all the way (cents, ten-thousandths), so nothing is lost on the way to the server's decimals.
const toCents = (money: number) => Math.round(Number((money * 100).toFixed(4)));
const inTenThousandths = (value: number) => Math.round(Number((value * 10_000).toFixed(2)));
/** a × b ÷ c, halves up. */
const share = (a: number, b: number, c: number) => {
  const [x, y, z] = [BigInt(a), BigInt(b), BigInt(c)];
  return Number((2n * x * y + z) / (2n * z));
};
const percentOf = (cents: number, percent: number) => share(cents, toCents(percent), 10_000);

const isSet = (o: RunningOffer) => o.kind === "SetPrice" || o.kind === "BuyGet";
const isFor = (o: RunningOffer, l: OfferLine) =>
  (o.items.length === 0 && o.groups.length === 0) ||
  o.items.includes(l.itemCode) ||
  (l.groupCode !== null && o.groups.includes(l.groupCode));

/** What a line saves by itself, in cents. */
function ownSaving(o: RunningOffer, l: OfferLine): number {
  if (isSet(o) || !isFor(o, l) || l.quantity < (o.quantity ?? 0)) return 0;
  const quantity = inTenThousandths(l.quantity);
  const price = toCents(l.unitPrice);
  if (o.kind === "PercentOff") return percentOf(share(quantity, price, 10_000), o.value);
  return l.isPack ? 0 : share(quantity, Math.min(toCents(o.value), price), 10_000);
}

/** The lines with units in a set, and the part of the saving each gets by the value of those units. */
function setSavings(o: RunningOffer, lines: OfferLine[], taken: Set<number>) {
  const units = lines
    .flatMap((l, line) =>
      !taken.has(line) &&
      !l.isPack &&
      isFor(o, l) &&
      Number.isInteger(l.quantity) &&
      l.quantity > 0 &&
      l.quantity <= maxUnits
        ? Array.from({ length: l.quantity }, () => ({ line, price: toCents(l.unitPrice) }))
        : [],
    )
    .sort((a, b) => b.price - a.price); // equal prices stay in the order of the lines
  const buy = o.quantity ?? 1;
  const size = buy + (o.kind === "BuyGet" ? (o.freeQuantity ?? 1) : 0);
  const values = new Map<number, number>();
  let saved = 0;
  for (let start = 0; start + size <= units.length; start += size) {
    const set = units.slice(start, start + size);
    const saving =
      o.kind === "SetPrice"
        ? set.reduce((sum, u) => sum + u.price, 0) - toCents(o.value)
        : set.slice(buy).reduce((sum, u) => sum + percentOf(u.price, o.value), 0);
    if (saving <= 0) break; // the next ones are cheaper still
    saved += saving;
    for (const u of set) values.set(u.line, (values.get(u.line) ?? 0) + u.price);
  }
  const total = [...values.values()].reduce((sum, v) => sum + v, 0);
  let before = 0;
  let given = 0;
  return [...values]
    .sort(([a], [b]) => a - b)
    .map(([line, value]) => {
      before += value;
      const until = share(saved, before, total); // of all lines so far: the parts add up to the cent
      const saving = until - given;
      given = until;
      return { line, saving };
    });
}

/** The first of the best. */
const best = <T>(all: T[], of: (one: T) => number) =>
  all.reduce<T | undefined>((top, one) => (top === undefined || of(one) > of(top) ? one : top), undefined);

/**
 * What a basket gets: for each line its offer, or null. The same rules as the server's, which has the last word: both run the cases in
 * contracts/offer-cases.json. Each line gets one offer at most, the one that saves most; a set takes its lines only when it saves
 * more than they do by themselves. Equal: the first code.
 */
export function applyOffers(offers: RunningOffer[], lines: OfferLine[]): (LineOffer | null)[] {
  const sorted = [...offers].sort((a, b) => (a.code < b.code ? -1 : 1));
  const own = lines.map((l) =>
    best(
      sorted.map((offer) => ({ offer, saving: ownSaving(offer, l) })).filter((o) => o.saving > 0),
      (o) => o.saving,
    ),
  );
  const result = own.map((o) => o ?? null);
  const taken = new Set<number>();
  let sets = sorted.filter(isSet);
  while (sets.length > 0) {
    const top = best(
      sets.map((offer) => {
        const shares = setSavings(offer, lines, taken);
        return {
          offer,
          shares,
          gain: shares.reduce((sum, s) => sum + s.saving - (own[s.line]?.saving ?? 0), 0),
        };
      }),
      (s) => s.gain,
    );
    if (!top || top.gain <= 0) break;
    for (const { line, saving } of top.shares) {
      taken.add(line);
      result[line] = saving > 0 ? { offer: top.offer, saving } : null;
    }
    sets = sets.filter((o) => o !== top.offer);
  }
  return result.map((r) => r && { offer: r.offer, discount: r.saving / 100 });
}

/** Whether it runs at this moment by the shop's clock. `utcOffset`: minutes that clock is ahead of UTC. */
export function runsAt(offer: Pick<RunningOffer, "from" | "to">, now: Date, utcOffset: number): boolean {
  const time = new Date(now.getTime() + utcOffset * 60_000).toISOString().slice(11, 19);
  return (!offer.from || time >= offer.from) && (!offer.to || time < offer.to);
}
