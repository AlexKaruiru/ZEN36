"use client";

import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { ApprovalActions, changeFacts } from "@/components/approval-actions";
import { ChangeBadges } from "@/components/change-badges";
import { QueryState } from "@/components/query-state";
import { useUsers } from "@/components/settings/iam";
import { moduleName } from "@/components/settings/permission-picker";
import { Button, Card, CardBody, Facts, PageHeader, Section, StatusBadge, TextLink } from "@/components/ui";
import { ScreenLink, useCan, useScreenTab } from "@/components/workspace/workspace";
import { type Role, rolesApi } from "@/lib/api/settings/users";
import { msg } from "@/lib/i18n/msg";
import { actionName, areaName, everything, groupPermissions, splitPermission } from "@/lib/permissions";
import { RoleForm } from "./form";

export default function RoleScreen() {
  const id = useScreenTab().params.id ?? "";
  const role = useQuery({ queryKey: ["iam", "roles", id], queryFn: () => rolesApi.one(id) });
  return <QueryState query={role}>{(r) => <RolePage role={r} />}</QueryState>;
}

function RolePage({ role }: { role: Role }) {
  const { setTitle } = useScreenTab();
  useEffect(() => setTitle(role.name), [setTitle, role.name]);
  const queries = useQueryClient();
  const canManage = useCan("core.roles.manage");
  const canSeeUsers = useCan("core.users.view");
  const [editing, setEditing] = useState(false);

  if (editing) {
    return (
      <>
        <PageHeader title={msg("party.edit", { name: role.name })} description={msg("role.changeHint")} />
        <RoleForm
          role={role}
          onCancel={() => setEditing(false)}
          onSaved={(saved) => {
            queries.setQueryData(["iam", "roles", saved.id], saved);
            queries.invalidateQueries({ queryKey: ["iam", "roles"] });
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
            {role.name}
            <StatusBadge status={role.status} />
          </span>
        }
        description={role.code}
        actions={
          <>
            {canManage && (
              <Button variant="secondary" onClick={() => setEditing(true)}>
                {msg("common.edit")}
              </Button>
            )}
            <ApprovalActions
              name={role.name}
              record={{ status: role.status, createdBy: role.changedBy }}
              permission="core.roles.approve"
              effect={msg("role.approveEffect")}
              rejectEffect={msg(role.activatedAt ? "role.rejectChange" : "role.rejectNew")}
              approve={(remarks) => rolesApi.decide(role.id, "approve", remarks)}
              reject={(remarks) => rolesApi.decide(role.id, "reject", remarks)}
              refresh={[["iam"]]}
            />
          </>
        }
      />
      <div className="space-y-8">
        <Card>
          <CardBody>
            <Facts items={[{ label: msg("user.addedBy"), value: role.createdBy }, ...changeFacts(role)]} />
          </CardBody>
        </Card>
        <Section title={msg("role.may")}>
          <Permissions role={role} />
        </Section>
        {canSeeUsers && <Holders role={role} />}
      </div>
    </>
  );
}

const nameOf = (permission: string) => {
  const { action } = splitPermission(permission);
  return actionName(action);
};

/** Per module and area, with what a waiting change adds and takes away. */
function Permissions({ role }: { role: Role }) {
  const next = role.status === "Pending" ? role.proposedPermissions : null;
  const all = [...new Set([...role.permissions, ...(next ?? [])])];
  const within = (some: string[]) => (list: string[]) => list.filter((p) => some.includes(p));
  const modules = groupPermissions(all.filter((p) => p !== everything));
  return (
    <div className="space-y-3">
      {all.includes(everything) && (
        <Card>
          <CardBody>
            <ChangeBadges
              now={within([everything])(role.permissions)}
              next={next && within([everything])(next)}
              name={() => msg("role.everythingHint")}
            />
          </CardBody>
        </Card>
      )}
      {modules.map((m) => (
        <Card key={m.code}>
          <CardBody>
            <h3 className="mb-3 font-medium">{moduleName(m.code)}</h3>
            <dl className="space-y-2">
              {m.areas.map(({ area, permissions }) => (
                <div key={area} className="grid gap-x-4 gap-y-1.5 sm:grid-cols-[12rem_1fr]">
                  <dt className="text-muted text-sm">{areaName(area)}</dt>
                  <dd>
                    <ChangeBadges
                      now={within(permissions)(role.permissions)}
                      next={next && within(permissions)(next)}
                      name={nameOf}
                    />
                  </dd>
                </div>
              ))}
            </dl>
          </CardBody>
        </Card>
      ))}
      {all.length === 0 && (
        <Card>
          <CardBody>
            <ChangeBadges now={[]} next={null} />
          </CardBody>
        </Card>
      )}
    </div>
  );
}

function Holders({ role }: { role: Role }) {
  const users = useUsers();
  return (
    <Section title={msg("role.holders")}>
      <Card>
        <CardBody>
          <QueryState query={users}>
            {(all) => {
              const holders = all.filter((u) => u.roles.includes(role.code));
              if (holders.length === 0) return <p className="text-muted text-sm">{msg("role.noHolders")}</p>;
              return (
                <ul className="flex flex-wrap gap-x-5 gap-y-2 text-sm">
                  {holders.map((u) => (
                    <li key={u.id}>
                      <TextLink asChild>
                        <ScreenLink href={`/settings/users/${u.id}`}>{u.displayName}</ScreenLink>
                      </TextLink>
                    </li>
                  ))}
                </ul>
              );
            }}
          </QueryState>
        </CardBody>
      </Card>
    </Section>
  );
}
