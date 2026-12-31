import { readFileSync } from "node:fs";
import { expect, it } from "vitest";
import { applyOffers, type RunningOffer, runsAt } from "./engine";

interface Case {
  case: string;
  offers: (Partial<RunningOffer> & Pick<RunningOffer, "code" | "kind" | "value">)[];
  lines: { item: string; group?: string; quantity: number; price: number; pack?: boolean }[];
  expected: ({ offer: string; discount: number } | null)[];
}
/** The same file is run by .NET and Java: the three must agree to the cent. */
const cases: Case[] = JSON.parse(readFileSync("../contracts/offer-cases.json", "utf8"));

const rule = (o: Case["offers"][number]): RunningOffer => ({
  name: o.code,
  quantity: null,
  freeQuantity: null,
  items: [],
  groups: [],
  from: null,
  to: null,
  ...o,
});

it.each(cases)("$case", ({ offers, lines, expected }) => {
  const got = applyOffers(
    offers.map(rule),
    lines.map((l) => ({
      itemCode: l.item,
      groupCode: l.group ?? null,
      quantity: l.quantity,
      unitPrice: l.price,
      isPack: l.pack ?? false,
    })),
  );
  expect(got.map((g) => g && { offer: g.offer.code, discount: g.discount })).toEqual(expected);
});

it("follows the shop's clock, not the device's", () => {
  const happy = { from: "17:00:00", to: "19:00:00" };
  const at = (utc: string) => runsAt(happy, new Date(`2027-01-01T${utc}Z`), 180);
  expect([at("13:59:59"), at("14:00:00"), at("15:59:59"), at("16:00:00")]).toEqual([
    false,
    true,
    true,
    false,
  ]);
  expect(runsAt({ from: null, to: null }, new Date(), 180)).toBe(true);
});
