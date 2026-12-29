"use client";

import { useQuery } from "@tanstack/react-query";
import { QueryState } from "@/components/query-state";
import { Badge, Button, type Column, DataTable, EmptyState, PageHeader, StatusBadge } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import { appsApi, type ConnectedApp } from "@/lib/api/settings/apps";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";

/** When any of its keys was used last. */
const lastCall = (app: ConnectedApp) =>
  app.keys.reduce((last, k) => (k.lastUsedAt && k.lastUsedAt > last ? k.lastUsedAt : last), "");

const columns: Column<ConnectedApp>[] = [
  { accessorKey: "name", header: msg("app.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { accessorKey: "roleName", header: msg("app.role") },
  {
    id: "last",
    accessorFn: lastCall,
    header: msg("app.lastCall"),
    cell: ({ row }) => {
      const last = lastCall(row.original);
      return last ? formatDateTime(last) : msg("app.keyNever");
    },
  },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row: { original: a } }) =>
      a.isActive ? <StatusBadge status={a.status} /> : <Badge>{msg("app.off")}</Badge>,
  },
];

export default function ConnectedAppsScreen() {
  const { open } = useWorkspace();
  const apps = useQuery({ queryKey: ["iam", "apps"], queryFn: appsApi.list });
  const canManage = useCan("core.apps.manage");
  return (
    <>
      <PageHeader
        title={msg("menu.core.apps")}
        description={msg("app.intro")}
        actions={canManage && <Button onClick={() => open("/settings/apps/new")}>{msg("app.new")}</Button>}
      />
      <QueryState query={apps}>
        {(rows) => (
          <DataTable
            label={msg("menu.core.apps")}
            columns={columns}
            rows={rows}
            rowId={(a) => a.id}
            onRowClick={(a) => open(`/settings/apps/${a.id}`)}
            empty={<EmptyState title={msg("app.empty")} description={msg("app.emptyHint")} />}
          />
        )}
      </QueryState>
    </>
  );
}
