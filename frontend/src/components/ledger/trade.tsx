"use client";

import { type QueryClient, useQuery } from "@tanstack/react-query";
import { Combobox, TextLink } from "@/components/ui";
import { ScreenLink } from "@/components/workspace/workspace";
import { payablesApi, receivablesApi, type TradeApi } from "@/lib/api/ledger/trade";
import type { AccountType } from "@/lib/api/types";
import { msg } from "@/lib/i18n/msg";
import type { PickerProps } from "./pickers";

type MessageId = Parameters<typeof msg>[0];

/** Everything in which receivables and payables differ on screen. Texts: "ar.…" and "ap.…" with the same endings. */
export interface Side {
  key: "ar" | "ap";
  api: TradeApi;
  paths: Record<"documents" | "settlements" | "notes" | "refunds" | "parties", string>;
  titles: Record<"documents" | "settlements" | "notes" | "refunds" | "parties" | "aging", MessageId>;
  /** What a document's lines may be booked to, and the kind of account the party's balance is on. */
  lineAccounts: AccountType[];
  controlAccount: AccountType;
  tax: "output" | "input";
  hasCreditLimit: boolean;
  /** Bills carry the supplier's own invoice number. */
  hasPartyNumber: boolean;
}

export const receivables: Side = {
  key: "ar",
  api: receivablesApi,
  paths: {
    documents: "/ledger/receivables/invoices",
    settlements: "/ledger/receivables/receipts",
    notes: "/ledger/receivables/credit-notes",
    refunds: "/ledger/receivables/refunds",
    parties: "/ledger/receivables/customers",
  },
  titles: {
    documents: "menu.fin.receivables_invoices",
    settlements: "menu.fin.receivables_receipts",
    notes: "menu.fin.receivables_credit_notes",
    refunds: "menu.fin.receivables_refunds",
    parties: "menu.fin.receivables_customers",
    aging: "menu.fin.receivables_aging",
  },
  lineAccounts: ["Income"],
  controlAccount: "Asset",
  tax: "output",
  hasCreditLimit: true,
  hasPartyNumber: false,
};

export const payables: Side = {
  key: "ap",
  api: payablesApi,
  paths: {
    documents: "/ledger/payables/bills",
    settlements: "/ledger/payables/payments",
    notes: "/ledger/payables/debit-notes",
    refunds: "/ledger/payables/refunds",
    parties: "/ledger/payables/suppliers",
  },
  titles: {
    documents: "menu.fin.payables_bills",
    settlements: "menu.fin.payables_payments",
    notes: "menu.fin.payables_debit_notes",
    refunds: "menu.fin.payables_refunds",
    parties: "menu.fin.payables_suppliers",
    aging: "menu.fin.payables_aging",
  },
  lineAccounts: ["Expense", "Asset"], // a bill can also be for equipment or stock
  controlAccount: "Liability",
  tax: "input",
  hasCreditLimit: false,
  hasPartyNumber: true,
};

const partiesOf = (side: Side) => ({
  queryKey: ["ledger", side.key, "parties"],
  queryFn: side.api.parties,
});

/** The customers or suppliers: loaded once, reloaded when a screen changes them. */
export const useParties = (side: Side) => useQuery(partiesOf(side));

/** Where to send papers. Null when none is kept, or the user may not see the customers: then it is typed. */
export const partyEmail = (queries: QueryClient, side: Side, code: string) =>
  queries.ensureQueryData(partiesOf(side)).then(
    (all) => all.find((p) => p.code === code)?.email ?? null,
    () => null,
  );

/** `value` is the customer's or supplier's code. */
export function PartySelect({ side, placeholder, includeInactive, ...props }: PickerProps & { side: Side }) {
  const { data = [], isLoading } = useParties(side);
  const options = data
    .filter((p) => includeInactive || p.isActive)
    .map((p) => ({ value: p.code, label: p.name, hint: p.code }));
  return (
    <Combobox
      options={options}
      placeholder={isLoading ? msg("common.loading") : (placeholder ?? msg(`${side.key}.pickParty`))}
      {...props}
    />
  );
}

/** The customer's or supplier's name, opening their page. */
export function PartyLink({ side, code }: { side: Side; code: string }) {
  const { data: parties = [] } = useParties(side);
  return (
    <TextLink asChild>
      <ScreenLink href={`${side.paths.parties}/${code}`}>
        {parties.find((p) => p.code === code)?.name ?? code}
      </ScreenLink>
    </TextLink>
  );
}
