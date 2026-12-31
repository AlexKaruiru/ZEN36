import { useItemGroups, useItems } from "@/components/inventory/pickers";
import { Badge, type Tone } from "@/components/ui";
import type { Offer } from "@/lib/api/inventory/stock";
import { formatMoney, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

const tones: Record<Offer["state"], Tone> = {
  Waiting: "warning",
  Rejected: "danger",
  Coming: "primary",
  Running: "success",
  Ended: "neutral",
  Stopped: "neutral",
};

export const OfferBadge = ({ offer }: { offer: Offer }) => (
  <Badge tone={tones[offer.state]}>{msg(`offer.state.${offer.state}`)}</Badge>
);

/** A time travels with seconds; people read and type it without. */
export const shortTime = (time: string | null) => time?.slice(0, 5) ?? "";

/** "3 for 100.00", "Buy 2, get 1 free", "10% off, from 6" */
export function offerSays(o: Pick<Offer, "kind" | "value" | "quantity" | "freeQuantity">): string {
  const quantity = o.quantity ?? 1;
  if (o.kind === "SetPrice") return msg("offer.says.SetPrice", { quantity, value: formatMoney(o.value) });
  if (o.kind === "BuyGet")
    return msg(o.value === 100 ? "offer.says.free" : "offer.says.BuyGet", {
      quantity,
      free: o.freeQuantity ?? 1,
      value: formatNumber(o.value),
    });
  const what = msg(`offer.says.${o.kind}`, {
    value: o.kind === "PercentOff" ? formatNumber(o.value) : formatMoney(o.value),
  });
  return quantity > 1 ? msg("offer.says.from", { what, quantity }) : what;
}

/** "17:00 – 19:00", or the one end that is set; empty for the whole day. */
export function offerHours({ from, to }: Pick<Offer, "from" | "to">): string {
  if (from && to) return `${shortTime(from)} – ${shortTime(to)}`;
  if (from) return msg("offer.hoursFrom", { from: shortTime(from) });
  return to ? msg("offer.hoursTo", { to: shortTime(to) }) : "";
}

export const offerDays = ({ days }: Pick<Offer, "days">) =>
  days.length === 7 ? msg("offer.everyDay") : days.map((d) => msg(`desk.day.${d}`)).join(", ");

/** What an offer is for, by name: "Drinks, Bread". */
export function useOfferScope() {
  const { data: items = [] } = useItems();
  const { data: groups = [] } = useItemGroups();
  const itemNames = new Map(items.map((i) => [i.code, i.name]));
  const groupNames = new Map(groups.map((g) => [g.code, g.name]));
  return (offer: Pick<Offer, "items" | "groups">) =>
    [
      ...offer.groups.map((c) => groupNames.get(c) ?? c),
      ...offer.items.map((c) => itemNames.get(c) ?? c),
    ].join(", ") || msg("offer.everything");
}
