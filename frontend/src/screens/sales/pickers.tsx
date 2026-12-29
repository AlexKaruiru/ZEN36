"use client";

import { useQuery } from "@tanstack/react-query";
import { PartyLink, receivables } from "@/components/ledger/trade";
import { Combobox } from "@/components/ui";
import { useCan } from "@/components/workspace/workspace";
import { sellingApi } from "@/lib/api/sales/selling";
import { msg } from "@/lib/i18n/msg";

/** What there is to choose from: people who sell may see neither the ledger nor the inventory. Under "ledger", so new customers show at once. */
export const useChoices = () =>
  useQuery({ queryKey: ["ledger", "sales-choices"], queryFn: sellingApi.choices });

const pickers = {
  customers: "ar.pickParty",
  items: "stock.pickItem",
  warehouses: "stock.pickWarehouse",
  incomeAccounts: "ledger.journal.pickAccount",
} as const;

/** Chooses one of them by its code. */
export function ChoiceSelect({
  of,
  value,
  onChange,
}: {
  of: keyof typeof pickers;
  value: string;
  onChange: (code: string) => void;
}) {
  const { data } = useChoices();
  const account = of === "incomeAccounts";
  return (
    <Combobox
      options={(data?.[of] ?? [])
        .filter((c) => c.isActive)
        .map((c) => ({
          value: c.code,
          label: account ? `${c.code} ${c.name}` : c.name,
          ...(!account && { hint: c.code }),
        }))}
      placeholder={msg(data ? pickers[of] : "common.loading")}
      value={value}
      onChange={onChange}
    />
  );
}

/** The customer's name; it opens their page for those who may see the receivables. */
export function CustomerName({ code, name }: { code: string; name?: string }) {
  const { data } = useChoices();
  if (useCan("fin.ar.view")) return <PartyLink side={receivables} code={code} />;
  return name ?? data?.customers.find((c) => c.code === code)?.name ?? code;
}
