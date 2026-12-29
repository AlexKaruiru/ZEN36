"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { type ClientSummary, clientsApi } from "@/lib/api/clients/clients";
import { formatDate, formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { moduleName } from "@/lib/screens";
import { StageBadge } from "./shared";

const columns: Column<ClientSummary>[] = [
  { accessorKey: "name", header: msg("client.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("client.code") },
  {
    accessorKey: "stack",
    header: msg("client.f.stack"),
    cell: ({ row }) => row.original.stack && msg(`client.v.${row.original.stack}`),
  },
  {
    id: "modules",
    header: msg("client.col.modules"),
    accessorFn: (c) => c.modules.map(moduleName).join(", "),
  },
  {
    accessorKey: "goLive",
    header: msg("client.f.goLive"),
    cell: ({ row }) => row.original.goLive && formatDate(row.original.goLive),
  },
  {
    accessorKey: "changedAt",
    header: msg("client.col.changed"),
    cell: ({ row }) => `${formatDateTime(row.original.changedAt)}, ${row.original.changedBy}`,
  },
  {
    accessorKey: "stage",
    header: msg("client.stage"),
    cell: ({ row }) => <StageBadge stage={row.original.stage} />,
  },
];

export default function ClientsScreen() {
  const { open } = useWorkspace();
  const clients = useQuery({ queryKey: ["clients"], queryFn: clientsApi.list });
  const add = useCan("clients.setups.manage") && (
    <Button onClick={() => open("/clients/new")}>{msg("client.new")}</Button>
  );
  return (
    <>
      <PageHeader title={msg("menu.clients")} description={msg("client.intro")} actions={add} />
      <QueryState query={clients}>
        {(rows) => (
          <DataTable
            label={msg("menu.clients")}
            columns={columns}
            rows={rows}
            rowId={(c) => c.id}
            onRowClick={(c) => open(`/clients/${c.id}`)}
            empty={<EmptyState title={msg("client.empty")} description={msg("client.newIntro")} />}
          />
        )}
      </QueryState>
    </>
  );
}
