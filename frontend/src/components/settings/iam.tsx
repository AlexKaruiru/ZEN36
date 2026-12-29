"use client";

import { useQuery } from "@tanstack/react-query";
import { organisationApi } from "@/lib/api/settings/organisation";
import { rolesApi, type SecurityEvent, type User, usersApi } from "@/lib/api/settings/users";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { makePassword } from "@/lib/temporary-password";
import { Badge, Button, type Column, Field, PasswordInput } from "../ui";

export const useUsers = (enabled = true) =>
  useQuery({ queryKey: ["iam", "users"], queryFn: usersApi.list, enabled });
export const useRoles = (enabled = true) =>
  useQuery({ queryKey: ["iam", "roles"], queryFn: rolesApi.list, enabled });

/** Company, branches and departments. */
export const useOrgUnits = (enabled = true) =>
  useQuery({ queryKey: ["iam", "units"], queryFn: organisationApi.list, enabled });

/** Someone was kept out, or something looks wrong. */
export const alarmingEvents: SecurityEvent["kind"][] = [
  "LoginFailed",
  "LockedOut",
  "Locked",
  "RefreshReuseDetected",
  "AppRefused",
];

export const eventColumns: Column<SecurityEvent>[] = [
  { accessorKey: "at", header: msg("event.when"), cell: ({ row }) => formatDateTime(row.original.at) },
  {
    id: "kind",
    header: msg("event.what"),
    meta: { primary: true },
    accessorFn: (e) => msg(`event.${e.kind}`),
    cell: ({ row: { original: e } }) =>
      alarmingEvents.includes(e.kind) ? (
        <Badge tone="danger">{msg(`event.${e.kind}`)}</Badge>
      ) : (
        msg(`event.${e.kind}`)
      ),
  },
  { accessorKey: "actor", header: msg("event.by") },
  { accessorKey: "detail", header: msg("event.detail") },
];

/** The one thing that matters most about an account, and whether a change waits for approval. */
export function UserBadges({ user }: { user: User }) {
  const waiting = user.status === "Pending";
  return (
    <span className="inline-flex flex-wrap gap-1.5">
      {user.isDisabled ? (
        <Badge>{msg("user.disabled")}</Badge>
      ) : user.isLocked ? (
        <Badge tone="danger">{msg("user.locked")}</Badge>
      ) : user.activatedAt ? (
        <Badge tone="success">{msg("common.active")}</Badge>
      ) : (
        !waiting && <Badge tone="danger">{msg("user.rejected")}</Badge>
      )}
      {waiting && (
        <Badge tone="warning">{msg(user.activatedAt ? "user.changeWaiting" : "user.newWaiting")}</Badge>
      )}
    </span>
  );
}

/** A password to hand to someone; they choose their own at the next sign-in. */
export function TemporaryPassword({ value, onChange }: { value: string; onChange: (value: string) => void }) {
  return (
    <div className="space-y-2">
      <Field label={msg("user.temporaryPassword")} required hint={msg("user.temporaryPasswordHint")}>
        <PasswordInput
          value={value}
          maxLength={128}
          autoComplete="new-password"
          onChange={(e) => onChange(e.target.value)}
        />
      </Field>
      <Button variant="soft" size="sm" onClick={() => onChange(makePassword())}>
        {msg("user.makePassword")}
      </Button>
    </div>
  );
}
