"use client";

import type { ReactNode } from "react";
import { type Column, DataTable, EmptyState } from "@/components/ui";
import { useWorkspace } from "@/components/workspace/workspace";
import type { Ticket } from "@/lib/api/crm/crm";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { PriorityBadge, paths, TicketBadge } from "./shared";

const columns = (ofOneAccount: boolean): Column<Ticket>[] => [
  { accessorKey: "subject", header: msg("crm.subject"), meta: { primary: true } },
  { accessorKey: "number", header: msg("ledger.col.number") },
  ...(ofOneAccount ? [] : [{ accessorKey: "accountName", header: msg("crm.account.one") }]),
  { accessorKey: "category", header: msg("crm.category") },
  { accessorKey: "assignedTo", header: msg("crm.assignedTo") },
  {
    accessorKey: "dueAt",
    header: msg("crm.resolveBy"),
    enableGlobalFilter: false,
    cell: ({ row }) => formatDateTime(row.original.dueAt),
  },
  {
    accessorKey: "priority",
    header: msg("crm.priority"),
    enableGlobalFilter: false,
    cell: ({ row }) => <PriorityBadge priority={row.original.priority} />,
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    enableGlobalFilter: false,
    cell: ({ row }) => <TicketBadge ticket={row.original} />,
  },
];

export function TicketTable({
  rows,
  toolbar,
  ofOneAccount = false,
  empty = msg("crm.tickets.empty"),
}: {
  rows: Ticket[];
  toolbar?: ReactNode;
  ofOneAccount?: boolean;
  empty?: string;
}) {
  const { open } = useWorkspace();
  return (
    <DataTable
      label={msg("menu.crm.tickets")}
      columns={columns(ofOneAccount)}
      rows={rows}
      rowId={(t) => t.id}
      onRowClick={(t) => open(`${paths.tickets}/${t.id}`)}
      searchable={!ofOneAccount || rows.length > 10}
      toolbar={toolbar}
      empty={<EmptyState title={empty} />}
    />
  );
}
