"use client";

import type { ReactNode } from "react";
import { Badge, type Column, DataTable, EmptyState } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { Opportunity } from "@/lib/api/crm/crm";
import { formatDate, formatMoney, today } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { isOpenDeal, paths, StageBadge } from "./shared";

export const isLate = (o: Opportunity) => isOpenDeal(o) && !!o.expectedClose && o.expectedClose < today();

export function CloseDate({ opportunity: o }: { opportunity: Opportunity }) {
  if (o.closedOn) return formatDate(o.closedOn);
  if (!o.expectedClose) return null;
  return (
    <span className="inline-flex items-center gap-2">
      {formatDate(o.expectedClose)}
      {isLate(o) && <Badge tone="warning">{msg("crm.late")}</Badge>}
    </span>
  );
}

const columns = (ofOneAccount: boolean): Column<Opportunity>[] => [
  { accessorKey: "title", header: msg("crm.opportunity.title"), meta: { primary: true } },
  ...(ofOneAccount ? [] : [{ accessorKey: "accountName", header: msg("crm.account.one") }]),
  { accessorKey: "number", header: msg("ledger.col.number") },
  { accessorKey: "owner", header: msg("crm.owner") },
  { accessorKey: "currencyCode", header: msg("doc.currency") },
  {
    accessorKey: "amount",
    header: msg("crm.amount"),
    meta: { numeric: true },
    cell: ({ row }) => formatMoney(row.original.amount),
  },
  {
    accessorKey: "probability",
    header: msg("crm.chance"),
    meta: { numeric: true },
    cell: ({ row }) => `${row.original.probability}%`,
  },
  {
    id: "close",
    accessorFn: (o) => o.closedOn ?? o.expectedClose,
    header: msg("crm.closes"),
    enableGlobalFilter: false,
    cell: ({ row }) => <CloseDate opportunity={row.original} />,
  },
  {
    accessorKey: "stage",
    header: msg("crm.stage"),
    enableGlobalFilter: false,
    cell: ({ row }) => <StageBadge stage={row.original.stage} />,
  },
];

export function OpportunityTable({
  rows,
  toolbar,
  ofOneAccount = false,
  empty = msg("crm.opportunities.empty"),
}: {
  rows: Opportunity[];
  toolbar?: ReactNode;
  ofOneAccount?: boolean;
  empty?: string;
}) {
  const { open } = useWorkspace();
  return (
    <DataTable
      label={msg("menu.crm.opportunities")}
      columns={columns(ofOneAccount)}
      rows={rows}
      rowId={(o) => o.id}
      onRowClick={(o) => open(`${paths.opportunities}/${o.id}`)}
      searchable={!ofOneAccount || rows.length > 10}
      toolbar={toolbar}
      empty={<EmptyState title={empty} />}
    />
  );
}
