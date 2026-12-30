"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ActionDialog } from "@/components/action-dialog";
import { ApprovalActions, changeFacts } from "@/components/approval-actions";
import { QueryState } from "@/components/query-state";
import { moduleName } from "@/components/settings/permission-picker";
import {
  Alert,
  Badge,
  Button,
  Card,
  CardBody,
  type Column,
  CopyButton,
  DataTable,
  Dialog,
  EmptyState,
  Facts,
  Field,
  Input,
  PageHeader,
  Section,
  StatusBadge,
} from "@/components/ui";
import { useCan, useScreenTab, useWorkspace } from "@/components/workspace/workspace";
import { type AppKey, appsApi, type ConnectedApp } from "@/lib/api/settings/apps";
import { hooksApi, type ImportHook } from "@/lib/api/settings/hooks";
import { formatDate, formatDateTime, formatNumber } from "@/lib/format";
import { msg } from "@/lib/i18n/msg";
import { actionName, areaName, groupPermissions, splitPermission } from "@/lib/permissions";
import { importKinds } from "@/screens/import/kinds";
import { AppForm } from "./form";

const refresh = [["iam"]];

export default function ConnectedAppScreen() {
  const id = useScreenTab().params.id ?? "";
  const app = useQuery({ queryKey: ["iam", "apps", id], queryFn: () => appsApi.one(id) });
  return <QueryState query={app}>{(a) => <AppPage app={a} />}</QueryState>;
}

function AppPage({ app }: { app: ConnectedApp }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(app.name), [setTitle, app.name]);
  const queries = useQueryClient();
  const canManage = useCan("core.apps.manage");
  const [editing, setEditing] = useState(false);
  const [switching, setSwitching] = useState(false);

  if (editing) {
    return (
      <>
        <PageHeader title={msg("party.edit", { name: app.name })} />
        <AppForm
          app={app}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            queries.setQueryData(["iam", "apps", saved.id], saved);
            queries.invalidateQueries({ queryKey: ["iam", "apps"] });
            setEditing(false);
          }}
        />
      </>
    );
  }
  return (
    <>
      <PageHeader
        title={
          <span className="flex flex-wrap items-center gap-3">
            {app.name}
            <StatusBadge status={app.status} />
            {!app.isActive && <Badge tone="danger">{msg("app.off")}</Badge>}
          </span>
        }
        description={app.code}
        actions={
          <>
            {canManage && (
              <>
                <Button variant="secondary" onClick={() => setEditing(true)}>
                  {msg("common.edit")}
                </Button>
                <Button variant="secondary" onClick={() => setSwitching(true)}>
                  {msg(app.isActive ? "app.switchOff" : "app.switchOn")}
                </Button>
              </>
            )}
            <ApprovalActions
              name={app.name}
              record={{ status: app.status, createdBy: app.changedBy }}
              permission="core.apps.approve"
              effect={msg("app.approveEffect")}
              rejectEffect={msg("app.rejectEffect")}
              approve={(remarks) => appsApi.decide(app.id, "approve", remarks)}
              reject={(remarks) => appsApi.decide(app.id, "reject", remarks)}
              refresh={refresh}
            />
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts
              items={[
                { label: msg("app.role"), value: app.roleName },
                { label: msg("app.signsAs"), value: app.signsAs },
                { label: msg("app.contact"), value: app.contact },
                { label: msg("app.limit"), value: formatNumber(app.requestsPerMinute) },
                {
                  label: msg("app.addresses"),
                  value: app.allowedAddresses.join(", ") || msg("app.anywhere"),
                },
                { label: msg("user.addedBy"), value: app.createdBy },
                ...changeFacts(app),
              ]}
            />
          </CardBody>
        </Card>
        <Keys app={app} canManage={canManage} />
        <Hooks app={app} canManage={canManage} />
        <Section title={msg("app.may")}>
          <Card>
            <CardBody className="space-y-6">
              <Allowed permissions={app.permissions} />
              {app.permissionsLeftOut.length > 0 && (
                <div className="space-y-3 text-muted">
                  <h3 className="font-medium text-sm">{msg("app.leftOut")}</h3>
                  <Allowed permissions={app.permissionsLeftOut} />
                </div>
              )}
            </CardBody>
          </Card>
        </Section>
      </div>
      <ActionDialog
        open={switching}
        onClose={() => setSwitching(false)}
        title={app.isActive ? msg("app.switchOffTitle", { name: app.name }) : msg("app.switchOn")}
        description={app.isActive ? msg("app.switchOffHint") : app.name}
        submitLabel={msg(app.isActive ? "app.switchOff" : "app.switchOn")}
        danger={app.isActive}
        action={() => appsApi.setActive(app.id, !app.isActive)}
        refresh={refresh}
      />
    </>
  );
}

/** "Finance: Accounts: View, Edit". */
function Allowed({ permissions }: { permissions: string[] }) {
  const actions = (list: string[]) => list.map((p) => actionName(splitPermission(p).action)).join(", ");
  return (
    <dl className="space-y-2 text-sm">
      {groupPermissions(permissions).map((m) => (
        <div key={m.code} className="grid gap-x-4 sm:grid-cols-[12rem_1fr]">
          <dt>{moduleName(m.code)}</dt>
          <dd>{m.areas.map((a) => `${areaName(a.area)}: ${actions(a.permissions)}`).join("; ")}</dd>
        </div>
      ))}
    </dl>
  );
}

/** Addresses where the app sends records for our lists, in its own words. */
function Hooks({ app, canManage }: { app: ConnectedApp; canManage: boolean }) {
  const { open } = useWorkspace();
  const hooks = useQuery({
    queryKey: ["iam", "apps", app.id, "hooks"],
    queryFn: () => hooksApi.list(app.id),
  });
  const columns: Column<ImportHook>[] = [
    { accessorKey: "name", header: msg("app.name"), meta: { primary: true } },
    {
      id: "list",
      header: msg("hook.list"),
      accessorFn: (h) => {
        const kind = importKinds.find((k) => k.target === h.target);
        return kind ? msg(kind.listTitle) : h.target;
      },
    },
    {
      accessorKey: "refused",
      header: msg("hook.waiting"),
      cell: ({ row: { original: h } }) =>
        h.refused > 0 ? <Badge tone="danger">{formatNumber(h.refused)}</Badge> : formatNumber(0),
    },
    {
      accessorKey: "isActive",
      header: msg("ledger.col.status"),
      cell: ({ row: { original: h } }) => (
        <Badge tone={h.isActive ? "success" : "neutral"}>{msg(h.isActive ? "hook.on" : "app.off")}</Badge>
      ),
    },
  ];
  return (
    <Section
      title={msg("hook.title")}
      description={msg("hook.intro")}
      actions={
        canManage && (
          <Button variant="secondary" onClick={() => open(`/settings/apps/${app.id}/hooks/new`)}>
            {msg("hook.new")}
          </Button>
        )
      }
    >
      <QueryState query={hooks}>
        {(rows) => (
          <DataTable
            label={msg("hook.title")}
            columns={columns}
            rows={rows}
            rowId={(h) => h.id}
            onRowClick={(h) => open(`/settings/apps/${app.id}/hooks/${h.id}`)}
            preview={false}
            empty={<EmptyState title={msg("hook.none")} />}
          />
        )}
      </QueryState>
    </Section>
  );
}

function KeyState({ of: key }: { of: AppKey }) {
  if (key.works) return <Badge tone="success">{msg("app.keyWorks")}</Badge>;
  return <Badge>{msg(key.revokedAt ? "app.keyRevoked" : "app.keyExpired")}</Badge>;
}

function Keys({ app, canManage }: { app: ConnectedApp; canManage: boolean }) {
  const [making, setMaking] = useState(false);
  const [days, setDays] = useState("365");
  const [made, setMade] = useState<string | null>(null);
  const [ending, setEnding] = useState<AppKey | null>(null);
  const approved = app.status === "Approved";

  const columns: Column<AppKey>[] = [
    { accessorKey: "prefix", header: msg("app.key"), meta: { primary: true } },
    { id: "state", header: msg("ledger.col.status"), cell: ({ row }) => <KeyState of={row.original} /> },
    {
      accessorKey: "expiresAt",
      header: msg("app.keyUntil"),
      cell: ({ row }) => formatDate(row.original.expiresAt.slice(0, 10)),
    },
    {
      accessorKey: "lastUsedAt",
      header: msg("app.keyLast"),
      cell: ({ row: { original: k } }) => (k.lastUsedAt ? formatDateTime(k.lastUsedAt) : msg("app.keyNever")),
    },
    { accessorKey: "lastAddress", header: msg("app.keyFrom") },
    {
      id: "end",
      header: "",
      enableSorting: false,
      cell: ({ row: { original: k } }) =>
        canManage &&
        k.works && (
          <Button variant="secondary" size="sm" onClick={() => setEnding(k)}>
            {msg("app.keyRevoke")}
          </Button>
        ),
    },
  ];

  return (
    <Section
      title={msg("app.keys")}
      description={msg("app.keysHint")}
      actions={
        canManage &&
        approved && (
          <Button variant="secondary" onClick={() => setMaking(true)}>
            {msg("app.keyNew")}
          </Button>
        )
      }
    >
      <DataTable
        label={msg("app.keys")}
        columns={columns}
        rows={app.keys}
        rowId={(k) => k.id}
        empty={<EmptyState title={msg(approved ? "app.noKeys" : "app.noKeysWaiting")} />}
      />
      <ActionDialog
        open={making}
        onClose={() => setMaking(false)}
        title={msg("app.keyNew")}
        submitLabel={msg("app.keyNew")}
        action={() => appsApi.makeKey(app.id, Number(days))}
        refresh={refresh}
        onDone={(answer) => setMade(answer.key)}
      >
        <Field label={msg("app.keyDays")} required hint={msg("app.keyDaysHint")}>
          <Input
            type="number"
            min={1}
            max={730}
            className="max-w-32"
            value={days}
            onChange={(e) => setDays(e.target.value)}
          />
        </Field>
      </ActionDialog>
      <ActionDialog
        open={ending !== null}
        onClose={() => setEnding(null)}
        title={msg("app.keyRevokeTitle")}
        description={msg("app.keyRevokeHint", { prefix: ending?.prefix ?? "" })}
        submitLabel={msg("app.keyRevoke")}
        danger
        action={() => appsApi.revokeKey(app.id, ending?.id ?? "")}
        refresh={refresh}
      />
      <MadeKey value={made} onClose={() => setMade(null)} />
    </Section>
  );
}

/** The whole key, this once: it closes only with the button. */
function MadeKey({ value, onClose }: { value: string | null; onClose: () => void }) {
  return (
    <Dialog open={value !== null} onOpenChange={() => {}} title={msg("app.keyMade")}>
      <div className="space-y-4 pb-3">
        <Alert>{msg("app.keyOnce")}</Alert>
        <code className="block select-all break-all rounded-md bg-subtle p-3 text-sm">{value}</code>
        <div className="flex flex-wrap justify-end gap-2">
          <CopyButton text={value ?? ""} />
          <Button onClick={onClose}>{msg("app.keyKept")}</Button>
        </div>
      </div>
    </Dialog>
  );
}
