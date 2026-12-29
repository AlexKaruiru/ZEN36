"use client";

import { useQuery } from "@tanstack/react-query";
import { PartyLink, payables } from "@/components/ledger/trade";
import { useCan } from "@/components/workspace/workspace";
import { purchasingApi } from "@/lib/api/procurement/purchasing";

/** What there is to choose from: people who buy may see neither the ledger nor the inventory. Under "ledger", so new suppliers show at once. */
export const useChoices = () =>
  useQuery({ queryKey: ["ledger", "purchase-choices"], queryFn: purchasingApi.choices });

/** The supplier's name; it opens their page for those who may see the payables. */
export function SupplierName({ code, name }: { code: string; name?: string }) {
  const { data } = useChoices();
  if (useCan("fin.ap.view")) return <PartyLink side={payables} code={code} />;
  return name ?? data?.suppliers.find((s) => s.code === code)?.name ?? code;
}
