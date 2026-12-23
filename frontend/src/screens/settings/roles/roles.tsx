"use client";

import { QueryState } from "@/components/query-state";
import { useRoles } from "@/components/settings/iam";
import { moduleName } from "@/components/settings/permission-picker";
import { Button, type Column, DataTable, EmptyState, PageHeader, StatusBadge } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { Role } from "@/lib/api/settings/users";
import { msg } from "@/lib/i18n/msg";
import { everything, groupPermissions } from "@/lib/permissions";

/** "Finance, Inventory": what a role is about, without listing a hundred permissions. */
function reach(role: Role) {
  const has = role.permissions.length > 0 ? role.permissions : role.proposedPermissions;
  if (has.includes(everything)) return msg("role.everything");
  return groupPermissions(has)
    .map((m) => moduleName(m.code))
    .join(", ");
}

const columns: Column<Role>[] = [
  { accessorKey: "name", header: msg("ledger.col.name"), meta: { primary: true } },
  { accessorKey: "code", header: msg("ledger.col.code") },
  { id: "reach", accessorFn: reach, header: msg("role.reach") },
  {
    accessorKey: "status",
    header: msg("ledger.col.status"),
    cell: ({ row }) => <StatusBadge status={row.original.status} />,
  },
];

export default function RolesScreen() {
  const { open } = useWorkspace();
  const roles = useRoles();
  const canManage = useCan("core.roles.manage");
  return (
    <>
      <PageHeader
        title={msg("menu.core.roles")}
        description={msg("role.intro")}
        actions={canManage && <Button onClick={() => open("/settings/roles/new")}>{msg("role.new")}</Button>}
      />
      <QueryState query={roles}>
        {(rows) => (
          <DataTable
            label={msg("menu.core.roles")}
            columns={columns}
            rows={rows}
            rowId={(r) => r.id}
            onRowClick={(r) => open(`/settings/roles/${r.id}`)}
            empty={<EmptyState title={msg("role.empty")} />}
          />
        )}
      </QueryState>
    </>
  );
}
