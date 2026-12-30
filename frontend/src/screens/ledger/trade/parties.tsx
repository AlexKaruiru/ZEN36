"use client";

import { useState } from "react";
import { ImportButton } from "@/components/import-button";
import { type Side, useParties } from "@/components/ledger/trade";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Party } from "@/lib/api/ledger/trade";
import { formatMoney } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PartyDialog } from "./party-dialog";

const creditLimit: Column<Party> = {
  accessorKey: "creditLimit",
  header: msg("party.creditLimit"),
  meta: { numeric: true },
  cell: ({ row }) =>
    row.original.creditLimit === null ? msg("party.noLimit") : formatMoney(row.original.creditLimit),
};
const columns: Column<Party>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "currencyCode", header: msg("doc.currency") },
  {
    accessorKey: "paymentTermsDays",
    header: msg("party.terms"),
    meta: { numeric: true },
    cell: ({ row }) => msg("party.days", { days: row.original.paymentTermsDays }),
  },
  creditLimit,
  { accessorKey: "taxNumber", header: msg("party.taxNumber") },
  {
    accessorKey: "isActive",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => (
      <Badge tone={row.original.isActive ? "success" : "neutral"}>
        {msg(row.original.isActive ? "common.active" : "common.inactive")}
      </Badge>
    ),
  },
];

export function PartiesScreen({ side }: { side: Side }) {
  const { open } = useWorkspace();
  const parties = useParties(side);
  const canAdd = useCan(`fin.${side.key}.edit`);
  const [adding, setAdding] = useState(false);
  const show = (c: Party) => open(`${side.paths.parties}/${c.code}`);
  return (
    <>
      <PageHeader
        title={msg(side.titles.parties)}
        description={msg(`${side.key}.parties.intro`)}
        actions={
          canAdd && (
            <>
              <ImportButton list={side.paths.parties} />
              <Button onClick={() => setAdding(true)}>{msg(`${side.key}.newParty`)}</Button>
            </>
          )
        }
      />
      <QueryState query={parties}>
        {(rows) => (
          <DataTable
            label={msg(side.titles.parties)}
            columns={columns.filter((c) => side.hasCreditLimit || c !== creditLimit)}
            rows={rows}
            rowId={(c) => c.id}
            onRowClick={show}
            empty={<EmptyState title={msg(`${side.key}.parties.empty`)} />}
          />
        )}
      </QueryState>
      {adding && <PartyDialog side={side} onClose={() => setAdding(false)} onSaved={show} />}
    </>
  );
}
