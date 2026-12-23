"use client";

import { useState } from "react";
import { QueryState } from "@/components/query-state";
import { UserBadges, useRoles, useUsers } from "@/components/settings/iam";
import { Button, type Column, DataTable, EmptyState, PageHeader } from "@/components/ui";
import { useCan, useWorkspace } from "@/components/workspace/workspace";
import type { User } from "@/lib/api/settings/users";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { UserDialog } from "./user-dialog";

/** What the user has, or would get while a new account waits. */
const rolesOf = (u: User) => (u.roles.length > 0 ? u.roles : u.proposedRoles);

export default function UsersScreen() {
  const { open } = useWorkspace();
  const users = useUsers();
  const canManage = useCan("core.users.manage");
  const { data: roles = [] } = useRoles(useCan("core.roles.view"));
  const [adding, setAdding] = useState(false);
  const roleNames = (u: User) =>
    rolesOf(u)
      .map((code) => roles.find((r) => r.code === code)?.name ?? code)
      .join(", ");
  const columns: Column<User>[] = [
    { accessorKey: "displayName", header: msg("ledger.col.name"), meta: { primary: true } },
    { accessorKey: "userName", header: msg("user.userName") },
    { accessorKey: "email", header: msg("user.email") },
    { id: "roles", accessorFn: roleNames, header: msg("menu.core.roles") },
    {
      accessorKey: "lastLoginAt",
      header: msg("user.lastSignIn"),
      enableGlobalFilter: false,
      cell: ({ row: { original: u } }) => (u.lastLoginAt ? formatDateTime(u.lastLoginAt) : msg("user.never")),
    },
    {
      accessorKey: "status",
      header: msg("ledger.col.status"),
      cell: ({ row }) => <UserBadges user={row.original} />,
    },
  ];
  return (
    <>
      <PageHeader
        title={msg("menu.core.users")}
        description={msg("user.intro")}
        actions={canManage && <Button onClick={() => setAdding(true)}>{msg("user.new")}</Button>}
      />
      <QueryState query={users}>
        {(rows) => (
          <DataTable
            label={msg("menu.core.users")}
            columns={columns}
            rows={rows}
            rowId={(u) => u.id}
            onRowClick={(u) => open(`/settings/users/${u.id}`)}
            empty={<EmptyState title={msg("user.empty")} />}
          />
        )}
      </QueryState>
      {adding && (
        <UserDialog onClose={() => setAdding(false)} onSaved={(u) => open(`/settings/users/${u.id}`)} />
      )}
    </>
  );
}
