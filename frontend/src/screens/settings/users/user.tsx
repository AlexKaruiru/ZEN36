"use client";

import { useQuery } from "@tanstack/react-query";
import { ChevronDown } from "lucide-react";
import { type ReactNode, useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions, changeFacts } from "@/components/approval-actions";
import { ChangeBadges } from "@/components/change-badges";
import { QueryState } from "@/components/query-state";
import { TemporaryPassword, UserBadges, useRoles } from "@/components/settings/iam";
import {
  Button,
  Card,
  CardBody,
  type Column,
  DataTable,
  EmptyState,
  Facts,
  Field,
  Input,
  Menu,
  MenuItem,
  PageHeader,
  Section,
  toast,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type SecurityEvent, type User, usersApi } from "@/lib/api/settings/users";
import { formatDateTime } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { UserDialog } from "./user-dialog";

export default function UserScreen() {
  const id = useScreenTab().params.id ?? "";
  const user = useQuery({ queryKey: ["iam", "users", id], queryFn: () => usersApi.one(id) });
  return <QueryState query={user}>{(u) => <UserPage user={u} />}</QueryState>;
}

function UserPage({ user }: { user: User }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(user.displayName), [setTitle, user.displayName]);
  const isSelf = useWorkspace().userName.toLowerCase() === user.userName.toLowerCase();
  const canManage = useCan("core.users.manage");
  const canApprove = useCan("core.users.approve");
  const canSeeEvents = useCan("core.security.view");
  const { data: roles = [] } = useRoles(useCan("core.roles.view"));
  const [dialog, setDialog] = useState<"roles" | Action | null>(null);
  const close = () => setDialog(null);
  const actions: Action[] = isSelf
    ? []
    : [
        ...(canManage
          ? ([
              "password",
              user.isLocked ? "unlock" : "lock",
              "endSessions",
              user.isDisabled ? "enable" : "disable",
            ] as const)
          : []),
        ...(canApprove ? ([user.passwordNeverExpires ? "expires" : "neverExpires"] as const) : []),
      ];

  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {user.displayName}
            <UserBadges user={user} />
          </span>
        }
        description={user.userName}
        actions={
          <>
            {actions.length > 0 && (
              <Menu
                trigger={
                  <Button variant="secondary">
                    {msg("user.account")}
                    <ChevronDown aria-hidden />
                  </Button>
                }
              >
                {actions.map((a) => (
                  <MenuItem key={a} danger={a === "lock" || a === "disable"} onSelect={() => setDialog(a)}>
                    {msg(`user.${a}`)}
                  </MenuItem>
                ))}
              </Menu>
            )}
            {canManage && (
              <Button variant="secondary" onClick={() => setDialog("roles")}>
                {msg("user.changeRoles")}
              </Button>
            )}
            {!isSelf && (
              <ApprovalActions
                name={user.displayName}
                record={{ status: user.status, createdBy: user.changedBy }}
                permission="core.users.approve"
                effect={msg(user.activatedAt ? "user.approveRoles" : "user.approveNew")}
                rejectEffect={msg(user.activatedAt ? "user.rejectRoles" : "user.rejectNew")}
                approve={(remarks) => usersApi.decide(user.id, "approve", remarks)}
                reject={(remarks) => usersApi.decide(user.id, "reject", remarks)}
                refresh={[["iam"]]}
              />
            )}
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody className="space-y-4">
            {isSelf && <p className="text-muted text-sm">{msg("user.own")}</p>}
            <Facts
              items={[
                { label: msg("user.email"), value: user.email },
                {
                  label: msg("user.lastSignIn"),
                  value: user.lastLoginAt ? formatDateTime(user.lastLoginAt) : msg("user.never"),
                },
                { label: msg("user.lockReason"), value: user.isLocked && user.lockReason },
                {
                  label: msg("user.passwordExpiry"),
                  value: user.passwordNeverExpires && msg("user.never"),
                },
                { label: msg("user.addedBy"), value: user.createdBy },
                ...changeFacts(user),
              ]}
            />
          </CardBody>
        </Card>
        <Section title={msg("menu.core.roles")}>
          <Card>
            <CardBody>
              <ChangeBadges
                now={user.roles}
                next={user.status === "Pending" ? user.proposedRoles : null}
                name={(code) => roles.find((r) => r.code === code)?.name ?? code}
              />
            </CardBody>
          </Card>
        </Section>
        {canSeeEvents && <Events userId={user.id} />}
      </div>
      {dialog === "roles" && <UserDialog user={user} onClose={close} />}
      {dialog && dialog !== "roles" && <AccountDialog user={user} action={dialog} onClose={close} />}
    </>
  );
}

type Action =
  "password" | "lock" | "unlock" | "endSessions" | "disable" | "enable" | "neverExpires" | "expires";

/** What takes effect at once, without a second person; each is in the security events. */
function AccountDialog({ user, action, onClose }: { user: User; action: Action; onClose: () => void }) {
  const [text, setText] = useState("");
  const calls: Record<Action, () => Promise<User>> = {
    password: () => usersApi.resetPassword(user.id, text),
    lock: () => usersApi.lock(user.id, text.trim()),
    unlock: () => usersApi.unlock(user.id),
    endSessions: () => usersApi.endSessions(user.id),
    disable: () => usersApi.setDisabled(user.id, true),
    enable: () => usersApi.setDisabled(user.id, false),
    neverExpires: () => usersApi.setNeverExpires(user.id, true),
    expires: () => usersApi.setNeverExpires(user.id, false),
  };
  const fields: Partial<Record<Action, ReactNode>> = {
    password: <TemporaryPassword value={text} onChange={setText} />,
    lock: (
      <Field label={msg("approval.reason")} required>
        <Input value={text} maxLength={200} onChange={(e) => setText(e.target.value)} />
      </Field>
    ),
  };
  return (
    <ActionDialog
      open
      onClose={onClose}
      title={`${msg(`user.${action}`)}: ${user.displayName}`}
      description={msg(`user.${action}Body`)}
      submitLabel={msg(`user.${action}`)}
      danger={action === "lock" || action === "disable"}
      action={calls[action]}
      refresh={[["iam"]]}
      onDone={() => toast.success(msg(`user.${action}Done`, { name: user.displayName }))}
    >
      {fields[action]}
    </ActionDialog>
  );
}

const eventColumns: Column<SecurityEvent>[] = [
  {
    accessorKey: "at",
    header: msg("event.when"),
    cell: ({ row }) => formatDateTime(row.original.at),
  },
  {
    accessorKey: "kind",
    header: msg("event.what"),
    meta: { primary: true },
    accessorFn: (e) => msg(`event.${e.kind}`),
  } as Column<SecurityEvent>,
  { accessorKey: "actor", header: msg("event.by") },
  { accessorKey: "detail", header: msg("event.detail") },
];

function Events({ userId }: { userId: string }) {
  const events = useQuery({
    queryKey: ["iam", "users", userId, "events"],
    queryFn: () => usersApi.events(userId),
  });
  return (
    <Section title={msg("event.title")}>
      <QueryState query={events}>
        {(rows) => (
          <DataTable
            label={msg("event.title")}
            columns={eventColumns}
            rows={rows}
            rowId={(e) => `${e.at} ${e.kind}`}
            searchable={rows.length > 10}
            pageSize={10}
            empty={<EmptyState title={msg("event.empty")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}
