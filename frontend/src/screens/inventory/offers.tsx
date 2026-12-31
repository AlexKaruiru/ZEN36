"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type Offer, stockApi } from "@/lib/api/inventory/stock";
import { formatDate } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { OfferBadge, offerSays, useOfferScope } from "./offer-parts";
import { paths } from "./shared";

export default function OffersScreen() {
  const { open } = useWorkspace();
  const canAdd = useCan("inv.setup.edit");
  const all = useQuery({ queryKey: ["inv", "offers"], queryFn: stockApi.offers });
  const scopeOf = useOfferScope();
  const columns: Column<Offer>[] = [
    { accessorKey: "name", header: msg("offer.name"), meta: { primary: true } },
    { accessorKey: "code", header: msg("ledger.col.number") },
    { id: "what", accessorFn: offerSays, header: msg("offer.what") },
    { id: "for", accessorFn: scopeOf, header: msg("offer.for") },
    {
      accessorKey: "firstDay",
      header: msg("offer.firstDay"),
      cell: ({ row }) => formatDate(row.original.firstDay),
    },
    {
      accessorKey: "lastDay",
      header: msg("offer.lastDay"),
      cell: ({ row }) => formatDate(row.original.lastDay),
    },
    {
      id: "state",
      accessorFn: (o) => msg(`offer.state.${o.state}`),
      header: msg("ledger.col.status"),
      cell: ({ row }) => <OfferBadge offer={row.original} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.inv.offers")}
        description={msg("offer.intro")}
        actions={canAdd && <Button onClick={() => open(`${paths.offers}/new`)}>{msg("offer.new")}</Button>}
      />
      <QueryState query={all}>
        {(rows) => (
          <DataTable
            label={msg("menu.inv.offers")}
            columns={columns}
            rows={rows}
            rowId={(o) => o.id}
            onRowClick={(o) => open(`${paths.offers}/${o.id}`)}
            empty={<EmptyState title={msg("offer.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
