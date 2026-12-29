"use client";

import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader, Select } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { quotesApi, type SalesQuote } from "@/lib/api/sales/quotes";
import { formatDate, formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { paths, QuoteBadge, quoteState } from "./shared";

const approved =
  (...states: ReturnType<typeof quoteState>[]) =>
  (q: SalesQuote) =>
    q.status === "Approved" && states.includes(quoteState(q));
const views = {
  all: () => true,
  pending: (q: SalesQuote) => q.status === "Pending",
  open: approved("open", "ending"),
  expired: approved("expired"),
  ordered: approved("ordered"),
  declined: approved("declined"),
};
type View = keyof typeof views;

/** Asked for by outcome, or old ones would be missing: the backend sends the newest 500. */
const outcomeOf = { ordered: "Ordered", declined: "Declined" } as const;

const columns: Column<SalesQuote>[] = [
  { accessorKey: "number", header: msg("ledger.col.number"), meta: { primary: true } },
  { accessorKey: "customerName", header: msg("ar.party") },
  {
    accessorKey: "quoteDate",
    header: msg("quote.date"),
    cell: ({ row }) => formatDate(row.original.quoteDate),
  },
  {
    accessorKey: "validUntil",
    header: msg("quote.validUntil"),
    cell: ({ row }) => formatDate(row.original.validUntil),
  },
  { accessorKey: "currencyCode", header: msg("doc.currency") },
  {
    accessorKey: "netTotal",
    header: msg("order.beforeTax"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.netTotal),
  },
  { accessorKey: "createdBy", header: msg("approval.enteredBy") },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <QuoteBadge quote={row.original} />,
  },
];

export default function QuotesScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("sales.orders.edit");
  const [view, setView] = useState<View>("all");
  const outcome =
    view === "all" ? undefined : view === "ordered" || view === "declined" ? outcomeOf[view] : "Open";
  const quotes = useQuery({
    queryKey: ["sales", "quotes", { outcome }],
    queryFn: () => quotesApi.list(outcome),
  });
  return (
    <>
      <PageHeader
        title={msg("menu.sales.quotes")}
        description={msg("quote.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.quotes}/new`)}>{msg("quote.new")}</Button>}
      />
      <QueryState query={quotes}>
        {(rows) => (
          <DataTable
            label={msg("menu.sales.quotes")}
            columns={columns}
            rows={rows.filter(views[view])}
            rowId={(q) => q.id}
            onRowClick={(q) => open(`${paths.quotes}/${q.id}`)}
            toolbar={
              <Select
                aria-label={msg("common.show")}
                value={view}
                onChange={(e) => setView(e.target.value as View)}
              >
                {(Object.keys(views) as View[]).map((v) => (
                  <option key={v} value={v}>
                    {msg(`quote.view.${v}`)}
                  </option>
                ))}
              </Select>
            }
            empty={<EmptyState title={msg(view === "all" ? "quote.empty" : "quote.noneInView")} />}
          />
        )}
      </QueryState>
    </>
  );
}
