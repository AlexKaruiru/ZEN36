import type { SoldModule } from "@/lib/api/clients/clients";

/** With what it needs, and what that needs. */
export function withNeeds(chosen: string[], code: string, sold: SoldModule[]): string[] {
  if (chosen.includes(code)) return chosen;
  const needs = sold.find((m) => m.code === code)?.needs ?? [];
  return [...needs.reduce((list, n) => withNeeds(list, n, sold), chosen), code];
}

/** Without it and without those that cannot do without it. */
export function withoutIt(chosen: string[], code: string, sold: SoldModule[]): string[] {
  const rest = chosen.filter((c) => c !== code);
  return rest
    .filter((c) => sold.find((m) => m.code === c)?.needs.includes(code))
    .reduce((list, c) => withoutIt(list, c, sold), rest);
}

/** What such an organisation usually starts with. */
export const usual: Record<string, string[]> = {
  business: ["fin", "tax", "sales", "proc", "inv", "hr", "rpt"],
  school: ["edu", "fin", "hr", "tax", "rpt"],
  hospital: ["hms", "fin", "inv", "proc", "hr", "tax", "rpt"],
  bank: ["bnk", "fin", "hr", "proc", "inv", "fa", "tax", "desk", "rpt"],
  sacco: ["bnk", "fin", "hr", "proc", "inv", "fa", "tax", "desk", "rpt"],
  other: ["fin", "hr", "tax", "rpt"],
};
